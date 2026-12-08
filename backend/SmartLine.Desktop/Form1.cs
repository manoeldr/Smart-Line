using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace SmartLine.Desktop;

public partial class Form1 : Form
{
    private readonly WebView2 _webView = new();
    private Process? _processoBackend;

    // Arquivo de configuração simples ao lado do .exe. Vazio (ou inexistente) = modo local
    // (sobe o próprio backend, como sempre funcionou). Com um IP preenchido = modo cliente
    // (não sobe backend nenhum, só conecta no servidor indicado pela rede).
    //
    // Decisão de 27/10: conectar-se a um servidor vale para UMA abertura. O aplicativo consome
    // o servidor.txt ao subir (guarda o endereço em ultimo-servidor.txt e esvazia o arquivo), e
    // toda abertura começa no modo local — uma estação fora da rede do servidor (notebook no
    // Wi-Fi, servidor desligado) não fica presa numa tela branca tentando conectar.
    private const string NomeArquivoServidor = "servidor.txt";
    private const string NomeArquivoUltimoServidor = "ultimo-servidor.txt";
    private const int PortaPadrao = 5278;
    private string _urlBackend = "http://localhost:5278";
    private bool _modoCliente;
    // Endereço do servidor desta abertura (modo cliente) ou o último usado (para a tela
    // Configurações → Servidor já vir preenchida)
    private string _enderecoServidor = "";

    // Preferências que são DESTE computador, e não da tela de um servidor: o tema. O localStorage
    // é por endereço, então o tema escolhido no modo local não valia na tela do servidor (e
    // vice-versa) — a estação "mudava de tema" ao conectar. Fica em preferencias.json ao lado do .exe.
    private const string NomeArquivoPreferencias = "preferencias.json";
    private string? _tema;
    // Id do script que injeta window.smartlineDesktop: trocado quando a situação muda (servidor, tema)
    private string? _idScriptSituacao;

    public Form1()
    {
        InitializeComponent();

        Text = "Smart Line Scan";
        WindowState = FormWindowState.Maximized;
        StartPosition = FormStartPosition.CenterScreen;

        _webView.Dock = DockStyle.Fill;
        Controls.Add(_webView);

        Load += Form1_Load;
        FormClosing += Form1_FormClosing;
    }

    /// <summary>Tema deste computador ("dark" ou "light"); nulo se nunca foi escolhido.</summary>
    internal string? Tema => _tema;

    /// <summary>
    /// Tudo o que precisa estar pronto antes de a janela abrir, feito atrás da tela de abertura:
    /// ler a configuração deste computador, subir o servidor local (ou alcançar o servidor da
    /// rede) e esperar ele responder. Não usa a janela nem o navegador.
    /// </summary>
    /// <param name="etapa">Recebe a linha que a tela de abertura mostra a cada passo.</param>
    internal async Task PrepararAsync(Action<string> etapa)
    {
        AvisarSeAtualizacaoFalhou();
        LerConfiguracaoServidor();

        if (_modoCliente)
        {
            etapa($"Conectando ao servidor {_enderecoServidor}…");
        }
        else
        {
            etapa("Iniciando o servidor local…");
            IniciarBackend();
        }

        if (!await AguardarBackendSubirAsync() && _modoCliente)
        {
            // Servidor fora do alcance: em vez de travar, abre no modo local (o endereço fica
            // guardado para tentar de novo em Configurações → Servidor).
            MessageBox.Show(
                $"Não foi possível conectar ao servidor em {_urlBackend}.\n\nVerifique se o PC central está ligado, com o SmartLine aberto, e se ambos estão na mesma rede.\n\nO Smart Line Scan vai abrir no modo local; para tentar de novo, use Configurações → Servidor.",
                "Servidor não encontrado", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _modoCliente = false;
            _urlBackend = "http://localhost:5278";
            etapa("Iniciando o servidor local…");
            IniciarBackend();
            await AguardarBackendSubirAsync();
        }

        etapa("Abrindo…");
    }

    // A janela só é mostrada depois do PrepararAsync (ver Inicializacao): aqui o servidor já
    // responde, e falta só o navegador.
    private async void Form1_Load(object? sender, EventArgs e)
    {
        try
        {
            // A janela do navegador sobe já na cor do tema, para não piscar em branco.
            var fundoDoTema = _tema == "dark" ? Color.FromArgb(24, 24, 27) : Color.White;
            BackColor = fundoDoTema;
            _webView.DefaultBackgroundColor = fundoDoTema;
            AplicarTemaNaBarraDeTitulo();
            await _webView.EnsureCoreWebView2Async(await AmbienteDoNavegadorAsync());
            // Pedidos da página (ex.: exportar o relatório em PDF sem a caixa de impressão)
            _webView.CoreWebView2.WebMessageReceived += WebView_WebMessageReceived;
            // A tela Configurações → Servidor precisa saber como ESTE computador está configurado.
            // Pela API não dava: em modo cliente a tela vem do servidor, e uma chamada de API
            // configuraria o servidor, não esta estação. O aplicativo é sempre o PC local.
            await InjetarSituacaoAsync();
            MostrarCarregando();

            // Cache de disco fora antes de abrir: a tela de uma versão nova (ou de outro servidor)
            // tem que ser a nova, não a guardada. Login e preferências não são tocados.
            try { await _webView.CoreWebView2.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.DiskCache); }
            catch { /* sem limpar: o servidor também manda o index.html como "não guardar" */ }
            _webView.CoreWebView2.Navigate(_urlBackend);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Erro ao iniciar: {ex.Message}\n\n{ex.StackTrace}", "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // Onde o WebView2 guarda o que é da tela (login, fila de gravações sem servidor, preferências).
    // Nome fixo ao lado do .exe: o padrão seria "<nome do exe>.WebView2", e o .exe mudou de nome
    // (SmartLine.Desktop → SmartLineScan, 28/10) — a pasta antiga é aproveitada na primeira abertura.
    private const string PastaNavegador = "navegador";
    private const string PastaNavegadorAntiga = "SmartLine.Desktop.exe.WebView2";

    private static async Task<CoreWebView2Environment> AmbienteDoNavegadorAsync()
    {
        var pasta = Path.Combine(AppContext.BaseDirectory, PastaNavegador);
        var antiga = Path.Combine(AppContext.BaseDirectory, PastaNavegadorAntiga);
        try
        {
            if (!Directory.Exists(pasta) && Directory.Exists(antiga)) Directory.Move(antiga, pasta);
        }
        catch { /* não deu para aproveitar: começa uma pasta nova (só pede o login de novo) */ }
        return await CoreWebView2Environment.CreateAsync(userDataFolder: pasta);
    }

    /// <summary>
    /// Tela de espera: a engrenagem da marca girando no sentido horário, na cor do tema, enquanto
    /// o backend ou o servidor não respondem (sem "Carregando…": a engrenagem já diz; só a troca
    /// de servidor mostra uma linha dizendo para onde está indo). É uma página inteira do
    /// navegador, não um controle do Windows, para ficar igual ao resto do sistema.
    /// </summary>
    /// <param name="texto">Nulo ou vazio = só a engrenagem.</param>
    private void MostrarCarregando(string? texto = null)
    {
        var escuro = _tema == "dark";
        var fundo = escuro ? "#18181b" : "#ffffff";
        var cor = escuro ? "#a1a1aa" : "#71717a"; // texto-3 do tema, como o indicador da tela
        var paragrafo = string.IsNullOrWhiteSpace(texto) ? "" : $"<p>{System.Net.WebUtility.HtmlEncode(texto)}</p>";
        _webView.CoreWebView2.NavigateToString($$$"""
            <!doctype html><html><head><meta charset="utf-8"><title>Smart Line Scan</title>
            <style>
              html,body{height:100%;margin:0;background:{{{fundo}}};color:{{{cor}}};font-family:'Segoe UI',system-ui,sans-serif}
              .c{height:100%;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:18px}
              .g{width:40px;height:40px;animation:r 1.6s linear infinite}
              @keyframes r{to{transform:rotate(360deg)}}
              p{margin:0;font-size:15px;letter-spacing:.01em}
            </style></head>
            <body><div class="c">
              <svg class="g" viewBox="0 0 24 24" aria-label="Carregando"><path fill="{{{cor}}}" fill-rule="evenodd" d="{{{EngrenagemSvg}}}"/></svg>
              {{{paragrafo}}}
            </div></body></html>
            """);
    }

    // O mesmo desenho de frontend/src/utils/engrenagem.ts (viewBox 0 0 24 24).
    private const string EngrenagemSvg =
        "M10.12 3.61 L10.45 1.11 L13.55 1.11 L13.88 3.61 L16.61 4.74 L18.60 3.20 L20.80 5.40 L19.26 7.39 " +
        "L20.39 10.12 L22.89 10.45 L22.89 13.55 L20.39 13.88 L19.26 16.61 L20.80 18.60 L18.60 20.80 L16.61 19.26 " +
        "L13.88 20.39 L13.55 22.89 L10.45 22.89 L10.12 20.39 L7.39 19.26 L5.40 20.80 L3.20 18.60 L4.74 16.61 " +
        "L3.61 13.88 L1.11 13.55 L1.11 10.45 L3.61 10.12 L4.74 7.39 L3.20 5.40 L5.40 3.20 L7.39 4.74 Z " +
        "M16.6 12 a4.6 4.6 0 1 0 -9.2 0 a4.6 4.6 0 1 0 9.2 0 Z";

    /// <summary>Põe (ou troca) o window.smartlineDesktop que toda página recebe antes de rodar.</summary>
    private async Task InjetarSituacaoAsync()
    {
        if (_idScriptSituacao is { } anterior)
            _webView.CoreWebView2.RemoveScriptToExecuteOnDocumentCreated(anterior);
        _idScriptSituacao = await _webView.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(
            $"window.smartlineDesktop = {SituacaoDesteComputador()};");
    }

    internal void LerPreferencias()
    {
        try
        {
            var caminho = Path.Combine(AppContext.BaseDirectory, NomeArquivoPreferencias);
            if (!File.Exists(caminho)) return;
            using var doc = JsonDocument.Parse(File.ReadAllText(caminho));
            if (doc.RootElement.TryGetProperty("tema", out var tema) && tema.ValueKind == JsonValueKind.String)
                _tema = tema.GetString();
        }
        catch { /* arquivo estranho: segue sem preferência */ }
    }

    private async Task SalvarTemaAsync(string tema)
    {
        _tema = tema == "dark" ? "dark" : "light";
        try
        {
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, NomeArquivoPreferencias),
                JsonSerializer.Serialize(new { tema = _tema }));
        }
        catch { /* sem permissão de escrita: vale só nesta abertura */ }
        AplicarTemaNaBarraDeTitulo();
        await InjetarSituacaoAsync();
    }

    // ── Barra de título do Windows na cor do tema ─────────────────────────────────────────
    // A barra de cima da janela é desenhada pelo Windows, não pela página. Pelo DWM dá para
    // pedir o modo escuro (Windows 10 20H1+) e, no Windows 11, a cor exata da barra e do texto —
    // as mesmas da barra do topo da tela (superficie / texto do tema). Onde a API não existe
    // (Windows mais antigo) a chamada falha em silêncio e a barra fica como o Windows quiser.
    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int atributo, ref int valor, int tamanho);

    private const int DwmwaUseImmersiveDarkMode = 20; // bool
    private const int DwmwaCaptionColor = 35;         // COLORREF (0x00BBGGRR), Windows 11
    private const int DwmwaTextColor = 36;            // COLORREF, Windows 11

    private void AplicarTemaNaBarraDeTitulo()
    {
        if (!IsHandleCreated) return;
        var escuro = _tema == "dark";
        // Cores do index.css: --superficie e --texto de cada tema
        var barra = escuro ? Color.FromArgb(24, 24, 27) : Color.White;
        var texto = escuro ? Color.FromArgb(244, 244, 245) : Color.FromArgb(24, 24, 27);
        try
        {
            var modoEscuro = escuro ? 1 : 0;
            DwmSetWindowAttribute(Handle, DwmwaUseImmersiveDarkMode, ref modoEscuro, sizeof(int));
            var corBarra = ColorRef(barra);
            DwmSetWindowAttribute(Handle, DwmwaCaptionColor, ref corBarra, sizeof(int));
            var corTexto = ColorRef(texto);
            DwmSetWindowAttribute(Handle, DwmwaTextColor, ref corTexto, sizeof(int));
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            // Windows sem DWM com esses atributos: fica a barra padrão
        }
    }

    private static int ColorRef(Color c) => c.R | (c.G << 8) | (c.B << 16);

    // Lê o servidor.txt ao lado do .exe. Se não existir, cria vazio (fica fácil de achar e editar
    // depois, sem precisar saber o nome do arquivo de cabeça). Uma linha só, com IP ou IP:porta.
    private void LerConfiguracaoServidor()
    {
        var caminhoArquivo = Path.Combine(AppContext.BaseDirectory, NomeArquivoServidor);

        if (!File.Exists(caminhoArquivo))
        {
            File.WriteAllText(caminhoArquivo, "");
        }

        var conteudo = File.ReadAllText(caminhoArquivo).Trim();
        var caminhoUltimo = Path.Combine(AppContext.BaseDirectory, NomeArquivoUltimoServidor);

        if (string.IsNullOrEmpty(conteudo))
        {
            _modoCliente = false;
            _urlBackend = "http://localhost:5278";
            // Só para a tela já sugerir o endereço da última vez.
            try { _enderecoServidor = File.Exists(caminhoUltimo) ? File.ReadAllText(caminhoUltimo).Trim() : ""; }
            catch { _enderecoServidor = ""; }
            return;
        }

        _modoCliente = true;
        _enderecoServidor = conteudo;
        // Aceita tanto "192.168.10.1" quanto "192.168.10.1:5278" já com porta customizada
        _urlBackend = conteudo.Contains(':') ? $"http://{conteudo}" : $"http://{conteudo}:{PortaPadrao}";

        // Vale só para esta abertura: a próxima começa no modo local (ver o comentário no topo).
        try
        {
            File.WriteAllText(caminhoUltimo, conteudo);
            File.WriteAllText(caminhoArquivo, "");
        }
        catch { /* sem permissão de escrita: continua como estação também na próxima vez */ }
    }

    // Sobe o backend (SmartLine.API.exe) como processo filho, oculto, na mesma pasta do app.
    // Só é chamado em modo local — no modo cliente, o backend já está rodando em outra máquina.
    private void IniciarBackend()
    {
        var caminhoBackend = Path.Combine(AppContext.BaseDirectory, "SmartLine.API.exe");

        var startInfo = new ProcessStartInfo
        {
            FileName = caminhoBackend,
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
        };

        // Força a porta explicitamente — em produção (fora do dotnet run/launchSettings.json),
        // o Kestrel usa 5000 por padrão, mas o resto do app assume 5278.
        // Escuta em todas as interfaces (0.0.0.0), não só em localhost: este PC é o servidor das
        // estações, que apontam para o IP dele no servidor.txt delas. Quem não usa estações não
        // é afetado — sem a regra de firewall da porta 5278, ninguém de fora alcança.
        startInfo.EnvironmentVariables["ASPNETCORE_URLS"] = "http://0.0.0.0:5278";

        _processoBackend = new Process { StartInfo = startInfo };
        _processoBackend.Start();
    }

    // Espera o backend (local ou remoto) responder antes de navegar — evita mostrar erro de
    // conexão recusada. Devolve false se não respondeu (em modo cliente: servidor fora do alcance).
    private async Task<bool> AguardarBackendSubirAsync()
    {
        // Timeout curto por tentativa — sem isso, o HttpClient pode esperar até 100s por tentativa
        // quando o IP está inalcançável, fazendo o app parecer travado por minutos em vez de segundos.
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        for (var tentativa = 0; tentativa < 15; tentativa++)
        {
            try
            {
                var resposta = await http.GetAsync($"{_urlBackend}/api/licenca/status");
                if (resposta.IsSuccessStatusCode || (int)resposta.StatusCode == 403) return true;
            }
            catch
            {
                // backend ainda não respondeu — tenta de novo
            }
            await Task.Delay(500);
        }
        return false;
    }

    // Mensagens da página (window.chrome.webview.postMessage):
    //   { "tipo": "exportarPdf", "nome": "..." } — grava o PDF direto, sem a caixa de impressão do
    //     navegador: só o "Salvar como" do Windows, já com o nome padrão do arquivo;
    //   { "tipo": "enviarEmail", "nome", "para", "assunto", "mensagem" } — grava o PDF numa pasta
    //     temporária e abre a mensagem no programa de e-mail com ele anexado (ver EmailMapi);
    //   { "tipo": "testarServidor", "endereco" } — vê se o servidor responde (sem CORS, é o app
    //     que consulta, não a página);
    //   { "tipo": "salvarServidor", "modo": "servidor"|"cliente", "endereco" } — grava o
    //     servidor.txt DESTE computador e reinicia o aplicativo;
    //   { "tipo": "liberarFirewall" } — cria as regras de entrada do Windows (pede elevação);
    //   { "tipo": "criarAtalho" } — cria o atalho "Smart Line Scan" na área de trabalho;
    //   { "tipo": "salvarTema", "tema": "light"|"dark" } — tema deste computador (preferencias.json);
    //   { "tipo": "atualizar", "url", "versao" } — baixa o pacote da release, troca os arquivos
    //     deste computador e reabre o programa (ver AtualizarAsync).
    private async void WebView_WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return;
            var tipo = doc.RootElement.TryGetProperty("tipo", out var t) ? t.GetString() : null;

            string Campo(string campo) => doc.RootElement.TryGetProperty(campo, out var v) ? v.GetString() ?? "" : "";

            switch (tipo)
            {
                case "testarServidor":
                    await TestarServidorAsync(Campo("endereco"));
                    return;
                case "salvarServidor":
                    await TrocarServidorAsync(Campo("modo"), Campo("endereco"));
                    return;
                case "salvarTema":
                    await SalvarTemaAsync(Campo("tema"));
                    return;
                case "liberarFirewall":
                    await LiberarFirewallAsync();
                    return;
                case "criarAtalho":
                    await CriarAtalhoAsync();
                    return;
                case "atualizar":
                    await AtualizarAsync(Campo("url"), Campo("versao"));
                    return;
            }

            if (tipo != "exportarPdf" && tipo != "enviarEmail") return;

            var nome = doc.RootElement.TryGetProperty("nome", out var n) ? n.GetString() : null;
            var nomeArquivo = string.IsNullOrWhiteSpace(nome) ? "SmartLineScan_Relatorio" : nome!;

            if (tipo == "exportarPdf")
            {
                await ExportarPdfAsync(nomeArquivo);
            }
            else if (tipo == "enviarEmail")
            {
                await EnviarEmailAsync(nomeArquivo, Campo("para"), Campo("assunto"), Campo("mensagem"));
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Não foi possível atender o pedido da tela: {ex.Message}", "Smart Line Scan", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task ExportarPdfAsync(string nomeSugerido)
    {
        using var dialogo = new SaveFileDialog
        {
            Title = "Salvar relatório em PDF",
            Filter = "PDF (*.pdf)|*.pdf",
            FileName = nomeSugerido + ".pdf",
            AddExtension = true,
            OverwritePrompt = true,
        };
        if (dialogo.ShowDialog(this) != DialogResult.OK) return;

        var opcoes = OpcoesPdf();
        var ok = await _webView.CoreWebView2.PrintToPdfAsync(dialogo.FileName, opcoes);
        if (!ok)
        {
            MessageBox.Show("Não foi possível gravar o PDF.", "Exportar PDF", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        // Avisa a página, que mostra "PDF salvo" e o caminho
        _webView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new { tipo = "pdfExportado", caminho = dialogo.FileName }));
    }

    private async Task EnviarEmailAsync(string nomeArquivo, string para, string assunto, string mensagem)
    {
        var pasta = Path.Combine(Path.GetTempPath(), "SmartLineScan", "relatorios");
        Directory.CreateDirectory(pasta);
        var caminho = Path.Combine(pasta, nomeArquivo + ".pdf");

        var opcoes = OpcoesPdf();
        var ok = await _webView.CoreWebView2.PrintToPdfAsync(caminho, opcoes);
        if (!ok)
        {
            MessageBox.Show("Não foi possível gerar o PDF.", "Enviar por e-mail", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        // O MAPI abre a janela do programa de e-mail e só volta quando ela fecha: fora da thread da
        // interface, para o SmartLine não travar enquanto a pessoa escreve — mas numa thread STA,
        // que é o que o Outlook exige (numa thread comum a chamada falha sem aviso).
        var janela = Handle;
        var erro = await EmailMapi.AbrirMensagemEmThreadStaAsync(janela, para, assunto, mensagem, caminho);
        if (erro is null)
        {
            _webView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new { tipo = "emailAberto", caminho }));
            return;
        }

        // Sem Outlook clássico (ex.: só o "novo Outlook", que não aceita anexo de outro programa):
        // abre a mensagem por mailto: (destinatário, assunto e texto) e a pasta com o PDF
        // selecionado, para arrastar o anexo para a mensagem.
        try
        {
            var mailto = $"mailto:{Uri.EscapeDataString(para)}?subject={Uri.EscapeDataString(assunto)}&body={Uri.EscapeDataString(mensagem)}";
            Process.Start(new ProcessStartInfo(mailto) { UseShellExecute = true });
            Process.Start("explorer.exe", $"/select,\"{caminho}\"");
            _webView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new
            {
                tipo = "emailSemAnexo",
                caminho,
                mensagem = "A mensagem abriu sem o anexo: arraste o PDF da pasta que abriu para dentro dela.",
            }));
        }
        catch (Exception ex)
        {
            MessageBox.Show(erro + "\n\nO PDF foi gravado em:\n" + caminho + "\n\n" + ex.Message, "Enviar por e-mail", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _webView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new { tipo = "emailErro", mensagem = erro, caminho }));
        }
    }

    // Mesma saída do "Salvar como PDF" do navegador: A4 retrato, sem margem (a folha do
    // relatório já tem as suas), fundos e imagens (a folha timbrada) impressos.
    private CoreWebView2PrintSettings OpcoesPdf()
    {
        var opcoes = _webView.CoreWebView2.Environment.CreatePrintSettings();
        opcoes.Orientation = CoreWebView2PrintOrientation.Portrait;
        opcoes.PageWidth = 8.27;   // polegadas (210 mm)
        opcoes.PageHeight = 11.69; // polegadas (297 mm)
        opcoes.MarginTop = 0;
        opcoes.MarginBottom = 0;
        opcoes.MarginLeft = 0;
        opcoes.MarginRight = 0;
        opcoes.ShouldPrintBackgrounds = true;
        opcoes.ShouldPrintHeaderAndFooter = false;
        opcoes.ScaleFactor = 1;
        return opcoes;
    }

    // ── Configuração de servidor/estação (Configurações → Servidor) ─────────────────────
    // Tudo aqui é do computador LOCAL: o servidor.txt fica ao lado do .exe e só o aplicativo
    // consegue gravá-lo na máquina certa (em modo cliente a tela vem do servidor).

    private string SituacaoDesteComputador() => JsonSerializer.Serialize(new
    {
        modoCliente = _modoCliente,
        endereco = _enderecoServidor,
        porta = PortaPadrao,
        // Tema escolhido neste computador (vale em qualquer servidor que a tela mostre)
        tema = _tema,
        ips = IpsDaRede(),
        // Nome do computador: vai em toda chamada à API (cabeçalho X-SmartLine-Computador) e é
        // o que prende a medição ao PC em que ela foi iniciada.
        computador = Environment.MachineName,
        // Versão DESTE computador: numa estação ela pode ser diferente da do servidor, e é a
        // dela que a tela compara com a última publicada.
        versao = VersaoDoAplicativo(),
    });

    // Placas que não são rede de verdade: máquinas virtuais, WSL/Hyper-V, VPNs e afins. Mostrar
    // o IP delas só confunde quem vai digitar o endereço na estação — nenhuma estação chega por ali.
    private static readonly string[] PlacasVirtuais =
        ["virtualbox", "vmware", "hyper-v", "vethernet", "wsl", "docker", "tap-", "tap adapter",
         "tunnel", "tailscale", "zerotier", "loopback", "bluetooth", "npcap", "pseudo"];

    /// <summary>
    /// Endereços deste computador que uma estação consegue usar: IPv4 das placas de rede ligadas,
    /// sem as virtuais e sem o endereço que o Windows inventa quando a placa não acha a rede
    /// (169.254.x.x). Primeiro as placas com saída para a rede (com gateway), que é o caso normal.
    /// Se o filtro não sobrar nada, mostra tudo — melhor um endereço a mais que nenhum.
    /// </summary>
    private static string[] IpsDaRede()
    {
        var placas = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .ToList();

        static IEnumerable<string> Enderecos(NetworkInterface n) =>
            n.GetIPProperties().UnicastAddresses
                .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
                .Select(a => a.Address.ToString())
                .Where(ip => !ip.StartsWith("169.254."));

        static bool EhVirtual(NetworkInterface n)
        {
            var identificacao = (n.Description + " " + n.Name).ToLowerInvariant();
            return PlacasVirtuais.Any(identificacao.Contains);
        }

        static bool TemSaida(NetworkInterface n) =>
            n.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork);

        var reais = placas.Where(n => !EhVirtual(n)).ToList();
        var ips = reais.Where(TemSaida).SelectMany(Enderecos)
            .Concat(reais.Where(n => !TemSaida(n)).SelectMany(Enderecos))
            .Distinct()
            .ToArray();

        return ips.Length > 0 ? ips : placas.SelectMany(Enderecos).Distinct().ToArray();
    }

    private void Responder(object resposta) =>
        _webView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(resposta));

    private static string ComPorta(string endereco) =>
        endereco.Contains(':') ? endereco : $"{endereco}:{PortaPadrao}";

    /// <summary>O servidor indicado responde? Quem pergunta é o aplicativo (a página esbarraria no CORS).</summary>
    private async Task TestarServidorAsync(string endereco)
    {
        if (string.IsNullOrWhiteSpace(endereco))
        {
            Responder(new { tipo = "servidorTestado", ok = false, mensagem = "Informe o endereço do servidor." });
            return;
        }

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        try
        {
            var resposta = await http.GetAsync($"http://{ComPorta(endereco.Trim())}/api/licenca/status");
            var ok = resposta.IsSuccessStatusCode || (int)resposta.StatusCode == 403;
            Responder(new
            {
                tipo = "servidorTestado",
                ok,
                mensagem = ok ? "Servidor encontrado." : $"O endereço respondeu, mas não parece ser o Smart Line Scan (código {(int)resposta.StatusCode})."
            });
        }
        catch
        {
            Responder(new
            {
                tipo = "servidorTestado",
                ok = false,
                mensagem = "Não foi possível falar com esse endereço. Veja se o PC servidor está ligado com o Smart Line Scan aberto, na mesma rede, e com a porta liberada no firewall dele."
            });
        }
    }

    /// <summary>
    /// Atalho "Smart Line Scan" na área de trabalho, apontando para este .exe (o pacote é uma
    /// pasta descompactada, sem instalador). Pelo WScript.Shell, via PowerShell — refaz se já existir.
    /// </summary>
    private async Task CriarAtalhoAsync()
    {
        try
        {
            var exe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "SmartLineScan.exe");
            var atalho = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Smart Line Scan.lnk");
            static string Ps(string s) => s.Replace("'", "''");
            var comando =
                $"$s = (New-Object -ComObject WScript.Shell).CreateShortcut('{Ps(atalho)}'); " +
                $"$s.TargetPath = '{Ps(exe)}'; $s.WorkingDirectory = '{Ps(AppContext.BaseDirectory.TrimEnd('\\'))}'; " +
                $"$s.IconLocation = '{Ps(exe)},0'; $s.Description = 'Smart Line Scan'; $s.Save()";
            using var processo = Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -Command \"{comando}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
            })!;
            await processo.WaitForExitAsync();
            var ok = processo.ExitCode == 0 && File.Exists(atalho);
            Responder(new
            {
                tipo = "atalhoCriado",
                ok,
                mensagem = ok ? "Atalho criado na área de trabalho." : "O Windows não deixou criar o atalho.",
            });
        }
        catch (Exception ex)
        {
            Responder(new { tipo = "atalhoCriado", ok = false, mensagem = $"Não foi possível criar o atalho: {ex.Message}" });
        }
    }

    /// <summary>
    /// Conecta este computador a um servidor, ou volta ao modo local, sem fechar o programa:
    /// troca o endereço que a tela mostra (e sobe ou derruba o backend local conforme o caso).
    /// Vale até fechar — a próxima abertura é local (ver o comentário no topo). O endereço fica
    /// em ultimo-servidor.txt para a aba Servidor já vir preenchida.
    /// </summary>
    private async Task TrocarServidorAsync(string modo, string endereco)
    {
        var comoCliente = modo == "cliente";
        var valor = comoCliente ? endereco.Trim() : "";

        if (comoCliente && string.IsNullOrWhiteSpace(valor))
        {
            Responder(new { tipo = "servidorSalvo", ok = false, mensagem = "Informe o endereço do servidor." });
            return;
        }

        if (comoCliente)
        {
            // Só troca se o servidor estiver lá: sem resposta, a tela atual continua como está.
            var url = valor.Contains(':') ? $"http://{valor}" : $"http://{valor}:{PortaPadrao}";
            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) })
            {
                try
                {
                    var resposta = await http.GetAsync($"{url}/api/licenca/status");
                    if (!resposta.IsSuccessStatusCode && (int)resposta.StatusCode != 403)
                        throw new InvalidOperationException($"código {(int)resposta.StatusCode}");
                }
                catch (Exception ex)
                {
                    Responder(new { tipo = "servidorSalvo", ok = false, mensagem = $"Não foi possível conectar ao servidor em {valor} ({ex.Message}). Confira o endereço e se o servidor está ligado." });
                    return;
                }
            }

            try { File.WriteAllText(Path.Combine(AppContext.BaseDirectory, NomeArquivoUltimoServidor), valor); }
            catch { /* sem permissão de escrita: só não lembra o endereço */ }

            Responder(new { tipo = "servidorSalvo", ok = true, mensagem = $"Conectando ao servidor {valor}..." });
            _modoCliente = true;
            _enderecoServidor = valor;
            _urlBackend = url;
            // A tela vem do servidor agora: o backend deste computador não tem mais o que fazer.
            EncerrarBackend();
            MostrarCarregando($"Conectando ao servidor {valor}…");
        }
        else
        {
            Responder(new { tipo = "servidorSalvo", ok = true, mensagem = "Voltando ao modo local..." });
            _modoCliente = false;
            _urlBackend = "http://localhost:5278";
            if (_processoBackend is not { HasExited: false })
            {
                MostrarCarregando("Voltando ao modo local…");
                IniciarBackend();
                await AguardarBackendSubirAsync();
            }
        }

        await InjetarSituacaoAsync();
        _webView.CoreWebView2.Navigate(_urlBackend);
    }

    internal void EncerrarBackend()
    {
        try
        {
            if (_processoBackend is { HasExited: false }) _processoBackend.Kill(entireProcessTree: true);
        }
        catch { /* já saiu */ }
        _processoBackend = null;
    }

    /// <summary>
    /// Cria as regras de entrada do Windows para este PC servir as estações e receber os WISE:
    /// 5278 (sistema), 1883 (WISE) e ping. Precisa de elevação — o Windows pede a confirmação
    /// uma vez só, porque tudo vai num arquivo de comandos.
    /// </summary>
    private async Task LiberarFirewallAsync()
    {
        var bat = Path.Combine(Path.GetTempPath(), "smartline-firewall.bat");
        var comandos = new[]
        {
            "@echo off",
            Regra("Smart Line Scan - API", $"protocol=TCP localport={PortaPadrao}"),
            Regra("Smart Line Scan - MQTT", "protocol=TCP localport=1883"),
            Regra("Smart Line Scan - Ping", "protocol=icmpv4:8,any"),
            "exit /b 0",
        };

        try
        {
            File.WriteAllLines(bat, comandos);
            using var processo = Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c \"{bat}\"",
                UseShellExecute = true,   // obrigatório para pedir elevação
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            });
            // Esperar sem travar a janela: a pessoa ainda tem que confirmar no Windows.
            using var prazo = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            var terminou = false;
            if (processo is not null)
            {
                try
                {
                    await processo.WaitForExitAsync(prazo.Token);
                    terminou = true;
                }
                catch (OperationCanceledException)
                {
                    // demorou demais — segue como não concluído
                }
            }

            var ok = terminou && processo!.ExitCode == 0;
            Responder(new
            {
                tipo = "firewallResultado",
                ok,
                mensagem = ok
                    ? $"Portas liberadas no firewall deste computador ({PortaPadrao}, 1883 e ping)."
                    : $"O Windows não aceitou criar as regras. Peça para a TI liberar as portas {PortaPadrao} e 1883 de entrada."
            });
        }
        catch (Exception ex)
        {
            // Cancelar a janela do Windows cai aqui (ERROR_CANCELLED)
            Responder(new
            {
                tipo = "firewallResultado",
                ok = false,
                mensagem = $"Não foi possível liberar no firewall: {ex.Message}"
            });
        }
        finally
        {
            try { File.Delete(bat); } catch { /* arquivo temporário */ }
        }
    }

    private static string Regra(string nome, string filtro) =>
        $"netsh advfirewall firewall delete rule name=\"{nome}\" >nul 2>&1" + Environment.NewLine +
        $"netsh advfirewall firewall add rule name=\"{nome}\" dir=in action=allow {filtro} >nul || exit /b 1";

    // ── Atualização pela release do GitHub ─────────────────────────────────────────────
    // Quem baixa e troca os arquivos é este programa, no computador em que a pessoa está: a
    // tela só avisa e pergunta (numa estação, a tela vem do servidor — pela API atualizaríamos
    // o servidor em vez da estação).

    /// <summary>
    /// A troca de arquivos da última atualização falhou? O script não tem tela: ele deixa o
    /// motivo num arquivo, e quem avisa é o programa quando abre (uma vez só).
    /// </summary>
    private static void AvisarSeAtualizacaoFalhou()
    {
        var aviso = Path.Combine(AppContext.BaseDirectory, "atualizacao-falhou.txt");
        if (!File.Exists(aviso)) return;

        var motivo = "";
        try { motivo = File.ReadAllText(aviso).Trim(); } catch { /* o aviso é o que importa */ }

        MessageBox.Show(
            $"A última atualização não foi concluída e o sistema voltou para a versão anterior.\n\n{motivo}\n\n" +
            "Veja o arquivo atualizacao.log na pasta do programa.",
            "Atualização", MessageBoxButtons.OK, MessageBoxIcon.Warning);

        try { File.Delete(aviso); } catch { /* na próxima abertura avisa de novo */ }
    }

    /// <summary>Versão deste executável ("1.1.0"), a mesma que o pacote publica.</summary>
    internal static string VersaoDoAplicativo()
    {
        var v = System.Reflection.Assembly.GetEntryAssembly()?.GetName().Version;
        return v is null ? "1.0.0" : $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}";
    }

    /// <summary>Só baixamos de onde as releases ficam: HTTPS e domínio do GitHub.</summary>
    private static bool EnderecoConfiavel(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var endereco)
        && endereco.Scheme == Uri.UriSchemeHttps
        && (endereco.Host.EndsWith(".github.com", StringComparison.OrdinalIgnoreCase)
            || endereco.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
            || endereco.Host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase));

    private async Task AtualizarAsync(string url, string versao)
    {
        if (!EnderecoConfiavel(url))
        {
            Responder(new { tipo = "atualizacaoErro", mensagem = "O endereço da atualização não é do GitHub. Nada foi baixado." });
            return;
        }

        var pastaTemporaria = Path.Combine(Path.GetTempPath(), "SmartLineScan", "atualizacao");
        var arquivoZip = Path.Combine(pastaTemporaria, "pacote.zip");
        var pastaNova = Path.Combine(pastaTemporaria, "novo");

        try
        {
            Responder(new { tipo = "atualizacaoAndamento", mensagem = "Baixando a atualização..." });

            Directory.CreateDirectory(pastaTemporaria);
            if (Directory.Exists(pastaNova)) Directory.Delete(pastaNova, true);

            using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) })
            await using (var origem = await http.GetStreamAsync(url))
            await using (var destino = File.Create(arquivoZip))
            {
                await origem.CopyToAsync(destino);
            }

            Responder(new { tipo = "atualizacaoAndamento", mensagem = "Preparando os arquivos..." });
            ZipFile.ExtractToDirectory(arquivoZip, pastaNova);

            // Confere que é mesmo o pacote do Smart Line Scan antes de trocar qualquer coisa.
            if (!File.Exists(Path.Combine(pastaNova, "SmartLineScan.exe"))
                || !File.Exists(Path.Combine(pastaNova, "SmartLine.API.exe")))
            {
                Responder(new { tipo = "atualizacaoErro", mensagem = "O pacote baixado não parece ser o do Smart Line Scan. Nada foi alterado." });
                return;
            }

            var script = Path.Combine(pastaTemporaria, "atualizar.ps1");
            File.WriteAllText(script, ScriptDeAtualizacao(pastaNova, AppContext.BaseDirectory, versao), new UTF8Encoding(true));

            Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{script}\" -ProcessoId {Environment.ProcessId}",
                UseShellExecute = false,
                CreateNoWindow = true,
            });

            Responder(new { tipo = "atualizacaoAndamento", mensagem = "Atualizando. O Smart Line Scan vai fechar e abrir de novo." });
            // Dá tempo de a tela mostrar o aviso antes de fechar; o script espera este processo sair.
            var saida = new System.Windows.Forms.Timer { Interval = 2000 };
            saida.Tick += (_, _) => { saida.Stop(); Application.Exit(); };
            saida.Start();
        }
        catch (Exception ex)
        {
            Responder(new { tipo = "atualizacaoErro", mensagem = $"Não foi possível atualizar: {ex.Message}" });
        }
    }

    /// <summary>
    /// O script que troca os arquivos. Precisa rodar fora do programa, porque ele substitui o
    /// próprio .exe: espera este processo fechar, guarda a versão anterior, copia a nova por
    /// cima e reabre. O que é desta instalação (.env, servidor.txt, banco e fotos) não é tocado;
    /// se algo falhar no meio, devolve a versão anterior.
    /// </summary>
    private static string ScriptDeAtualizacao(string pastaNova, string destino, string versao) => $$"""
        param([int]$ProcessoId)
        $ErrorActionPreference = 'Stop'
        $novo = '{{pastaNova.Replace("'", "''")}}'
        $destino = '{{destino.TrimEnd('\\').Replace("'", "''")}}'
        $registro = Join-Path $destino 'atualizacao.log'
        # O que é desta instalação e não vem no pacote
        $manter = @('.env', 'servidor.txt', 'ultimo-servidor.txt', 'preferencias.json', 'smartline.db', 'smartline.db-wal', 'smartline.db-shm', 'ImagesStopReason', 'atualizacao.log', 'navegador', 'SmartLine.Desktop.exe.WebView2', 'SmartLineScan.exe.WebView2')

        function Anotar($texto) {
            Add-Content $registro "$(Get-Date -Format 'dd/MM/yyyy HH:mm:ss')  $texto"
        }

        Anotar 'Atualizando para a versao {{versao}}'

        # 1. Espera o programa fechar (ate 60 s) e garante que nada ficou rodando
        for ($i = 0; $i -lt 120; $i++) {
            if (-not (Get-Process -Id $ProcessoId -ErrorAction SilentlyContinue)) { break }
            Start-Sleep -Milliseconds 500
        }
        Get-Process -Name 'SmartLine.API', 'SmartLineScan', 'SmartLine.Desktop' -ErrorAction SilentlyContinue | Stop-Process -Force
        Start-Sleep -Seconds 2

        # 2. Troca os arquivos, guardando a versao anterior
        $anterior = Join-Path $destino 'versao-anterior'
        Remove-Item $anterior -Recurse -Force -ErrorAction SilentlyContinue
        New-Item $anterior -ItemType Directory | Out-Null
        $trocados = @()
        try {
            # foreach (e nao ForEach-Object): dentro do pipeline a lista do que ja foi trocado
            # ficaria num escopo proprio e a restauracao nao teria o que devolver.
            foreach ($item in Get-ChildItem $novo -Force) {
                if ($manter -contains $item.Name) { continue }
                $alvo = Join-Path $destino $item.Name
                if (Test-Path $alvo) {
                    Move-Item $alvo (Join-Path $anterior $item.Name) -Force
                    $trocados += $item.Name
                }
                Copy-Item $item.FullName $alvo -Recurse -Force
            }
            # O .exe antigo (SmartLine.Desktop.exe, ate a 1.1.3) so vem no pacote enquanto ha instalacoes
            # antigas para atualizar; quando parar de vir, o que sobrou dele sai daqui.
            if (-not (Test-Path (Join-Path $novo 'SmartLine.Desktop.exe'))) {
                Get-ChildItem $destino -Filter 'SmartLine.Desktop.*' -File -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
            }
            Anotar 'Arquivos trocados com sucesso'
        }
        catch {
            Anotar "FALHOU: $($_.Exception.Message) - voltando a versao anterior"
            foreach ($nome in $trocados) {
                $alvo = Join-Path $destino $nome
                Remove-Item $alvo -Recurse -Force -ErrorAction SilentlyContinue
                Move-Item (Join-Path $anterior $nome) $alvo -Force -ErrorAction SilentlyContinue
            }
            Set-Content (Join-Path $destino 'atualizacao-falhou.txt') $_.Exception.Message
        }

        # 3. Abre de novo e limpa o que baixou (sem apagar a pasta deste script, que esta rodando)
        Start-Process (Join-Path $destino 'SmartLineScan.exe') -WorkingDirectory $destino
        Remove-Item $novo -Recurse -Force -ErrorAction SilentlyContinue
        Remove-Item (Join-Path (Split-Path $novo -Parent) 'pacote.zip') -Force -ErrorAction SilentlyContinue
        """;

    // Encerra o backend junto quando a janela fecha — evita processo fantasma rodando.
    // Não faz nada em modo cliente, já que não há backend local pra encerrar.
    private void Form1_FormClosing(object? sender, FormClosingEventArgs e)
    {
        try
        {
            if (_processoBackend is { HasExited: false })
            {
                _processoBackend.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // já pode ter encerrado sozinho
        }
    }
}