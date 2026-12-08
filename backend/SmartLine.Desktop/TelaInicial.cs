using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace SmartLine.Desktop;

/// <summary>
/// Tela de abertura: aparece assim que o programa é iniciado e fica até o sistema estar pronto
/// para abrir (o servidor local subir, ou o servidor da rede responder). Mostra o nome, a
/// versão, a engrenagem da marca girando e uma linha dizendo o que está sendo feito.
/// </summary>
/// <remarks>
/// É desenhada à mão (sem controles) para ficar nítida em qualquer escala de tela e nas cores
/// do tema escolhido neste computador. Não tem botão de fechar: dura poucos segundos e some
/// sozinha quando a janela principal abre.
/// </remarks>
internal sealed class TelaInicial : Form
{
    // Tamanho em pixels de uma tela a 100 %; o resto é multiplicado pela escala do Windows.
    private const int Largura = 640;
    private const int Altura = 380;
    private const int Margem = 56;

    // Uma volta a cada 1,6 s, como a engrenagem de "carregando" do resto do sistema.
    private const int IntervaloMs = 30;
    private const float GrausPorPasso = 360f * IntervaloMs / 1600f;

    private readonly System.Windows.Forms.Timer _relogio = new() { Interval = IntervaloMs };
    private readonly GraphicsPath _engrenagem = Engrenagem();
    private readonly Font _fonteTitulo = FonteDoTitulo();
    private readonly Font _fonteVersao = new("Segoe UI", 12f);
    private readonly Font _fontePequena = new("Segoe UI", 9f);

    private readonly Color _fundo;
    private readonly Color _texto;
    private readonly Color _textoFraco;
    private readonly Color _marca;
    private readonly Color _borda;

    private readonly string _versao;
    private string _etapa = "Iniciando…";
    private float _angulo;
    private bool _podeFechar;

    /// <param name="tema">"dark" para o tema escuro; qualquer outro valor (ou nulo) é o claro.</param>
    /// <param name="versao">Versão do programa, como "1.2.3".</param>
    public TelaInicial(string? tema, string versao)
    {
        var escuro = tema == "dark";
        // As mesmas cores do index.css: superficie, texto, texto-3 e borda de cada tema.
        _fundo = escuro ? Color.FromArgb(24, 24, 27) : Color.White;
        _texto = escuro ? Color.FromArgb(244, 244, 245) : Color.FromArgb(24, 24, 27);
        _textoFraco = escuro ? Color.FromArgb(161, 161, 170) : Color.FromArgb(113, 113, 122);
        _marca = escuro ? Color.FromArgb(39, 39, 42) : Color.FromArgb(228, 228, 231);
        _borda = escuro ? Color.FromArgb(63, 63, 70) : Color.FromArgb(212, 212, 216);
        _versao = versao;

        Text = "Smart Line Scan";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = true;
        BackColor = _fundo;
        DoubleBuffered = true;
        var escala = DeviceDpi / 96f;
        ClientSize = new Size((int)(Largura * escala), (int)(Altura * escala));
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
        catch { /* sem ícone: fica o padrão do Windows */ }

        _relogio.Tick += (_, _) =>
        {
            _angulo = (_angulo + GrausPorPasso) % 360f;
            Invalidate();
        };
        _relogio.Start();
    }

    /// <summary>Troca a linha que diz o que está sendo feito.</summary>
    public void Etapa(string texto)
    {
        _etapa = texto;
        Invalidate();
    }

    /// <summary>Fecha a tela (só o programa fecha; Alt+F4 durante a abertura é ignorado).</summary>
    public void Encerrar()
    {
        _podeFechar = true;
        Close();
    }

    // Sombra em volta da janela sem borda, para ela não "colar" no fundo da área de trabalho.
    protected override CreateParams CreateParams
    {
        get
        {
            const int CsDropShadow = 0x20000;
            var parametros = base.CreateParams;
            parametros.ClassStyle |= CsDropShadow;
            return parametros;
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Fechar no meio da abertura deixaria o servidor local rodando sem janela nenhuma.
        if (!_podeFechar && e.CloseReason == CloseReason.UserClosing)
            e.Cancel = true;
        base.OnFormClosing(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var escala = DeviceDpi / 96f;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(_fundo);

        // A engrenagem da marca, grande e clara, saindo pelo canto de cima à direita.
        using (var pincelMarca = new SolidBrush(_marca))
            DesenharEngrenagem(g, pincelMarca, ClientSize.Width - 40 * escala, 30 * escala, 300 * escala, 12f);

        using var pincelTexto = new SolidBrush(_texto);
        using var pincelFraco = new SolidBrush(_textoFraco);
        var x = Margem * escala;

        g.DrawString("Smart Line Scan", _fonteTitulo, pincelTexto, x - 5 * escala, 66 * escala);
        g.DrawString($"Versão {_versao}", _fonteVersao, pincelFraco, x, 122 * escala);

        // A engrenagem pequena girando e, embaixo, o que está sendo feito.
        DesenharEngrenagem(g, pincelFraco, x + 15 * escala, 242 * escala, 30 * escala, _angulo);
        g.DrawString(_etapa, _fontePequena, pincelFraco, x, 276 * escala);

        g.DrawString($"© {DateTime.Now.Year} Sanmartin", _fontePequena, pincelFraco, x, 334 * escala);

        using var caneta = new Pen(_borda);
        g.DrawRectangle(caneta, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
    }

    // A Archivo Black vem dentro do .exe. A coleção e a memória da letra precisam existir
    // enquanto alguma Font feita dela existir, por isso ficam guardadas aqui até o programa fechar.
    private static PrivateFontCollection? _letrasDoPrograma;
    private static IntPtr _memoriaDaLetra;

    /// <summary>
    /// A letra do nome do sistema: Archivo Black (Google Fonts), embutida no programa. Se por
    /// algum motivo ela não carregar, entra a Segoe UI em negrito, que todo Windows tem.
    /// </summary>
    private static Font FonteDoTitulo()
    {
        const float Tamanho = 26f;
        try
        {
            if (_letrasDoPrograma is null)
            {
                using var recurso = typeof(TelaInicial).Assembly.GetManifestResourceStream("ArchivoBlack.ttf")
                    ?? throw new InvalidOperationException("Letra do título não encontrada no programa.");
                var bytes = new byte[recurso.Length];
                recurso.ReadExactly(bytes);

                // O Windows guarda só o endereço: a cópia não pode ser liberada nem mudar de lugar.
                _memoriaDaLetra = Marshal.AllocCoTaskMem(bytes.Length);
                Marshal.Copy(bytes, 0, _memoriaDaLetra, bytes.Length);
                var colecao = new PrivateFontCollection();
                colecao.AddMemoryFont(_memoriaDaLetra, bytes.Length);
                _letrasDoPrograma = colecao;
            }

            return new Font(_letrasDoPrograma.Families[0], Tamanho, FontStyle.Regular);
        }
        catch
        {
            return new Font("Segoe UI", Tamanho, FontStyle.Bold);
        }
    }

    /// <summary>Desenha a engrenagem com o centro em (cx, cy), do tamanho pedido e girada.</summary>
    private void DesenharEngrenagem(Graphics g, Brush pincel, float cx, float cy, float tamanho, float graus)
    {
        var estado = g.Save();
        // O desenho está numa área de 24 x 24 com o centro em (12, 12).
        g.TranslateTransform(cx, cy);
        g.RotateTransform(graus);
        g.ScaleTransform(tamanho / 24f, tamanho / 24f);
        g.TranslateTransform(-12f, -12f);
        g.FillPath(pincel, _engrenagem);
        g.Restore(estado);
    }

    /// <summary>
    /// O mesmo desenho de frontend/src/utils/engrenagem.ts (área de 24 x 24): o contorno dos
    /// dentes e o furo do meio.
    /// </summary>
    private static GraphicsPath Engrenagem()
    {
        PointF[] contorno =
        [
            new(10.12f, 3.61f), new(10.45f, 1.11f), new(13.55f, 1.11f), new(13.88f, 3.61f),
            new(16.61f, 4.74f), new(18.60f, 3.20f), new(20.80f, 5.40f), new(19.26f, 7.39f),
            new(20.39f, 10.12f), new(22.89f, 10.45f), new(22.89f, 13.55f), new(20.39f, 13.88f),
            new(19.26f, 16.61f), new(20.80f, 18.60f), new(18.60f, 20.80f), new(16.61f, 19.26f),
            new(13.88f, 20.39f), new(13.55f, 22.89f), new(10.45f, 22.89f), new(10.12f, 20.39f),
            new(7.39f, 19.26f), new(5.40f, 20.80f), new(3.20f, 18.60f), new(4.74f, 16.61f),
            new(3.61f, 13.88f), new(1.11f, 13.55f), new(1.11f, 10.45f), new(3.61f, 10.12f),
            new(4.74f, 7.39f), new(3.20f, 5.40f), new(5.40f, 3.20f), new(7.39f, 4.74f)
        ];

        // Alternate: a área do círculo, por estar dentro do contorno, vira furo.
        var desenho = new GraphicsPath(FillMode.Alternate);
        desenho.AddPolygon(contorno);
        desenho.AddEllipse(12f - 4.6f, 12f - 4.6f, 9.2f, 9.2f);
        return desenho;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _relogio.Dispose();
            _engrenagem.Dispose();
            _fonteTitulo.Dispose();
            _fonteVersao.Dispose();
            _fontePequena.Dispose();
        }

        base.Dispose(disposing);
    }
}
