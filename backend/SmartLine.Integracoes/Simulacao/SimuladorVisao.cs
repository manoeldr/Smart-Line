using System.Globalization;
using System.Text.Json;
using SmartLine.Integracoes.ChavesApi;
using SmartLine.Integracoes.Visao;

namespace SmartLine.Integracoes.Simulacao;

/// <summary>O que o Desenvolvedor escolhe ao ligar o simulador.</summary>
/// <param name="Cameras">De 1 a 9, como o sistema de visão real.</param>
/// <param name="IntervaloSegundos">De quanto em quanto tempo cada câmera manda uma leitura (o contrato pede 5).</param>
/// <param name="GarrafasPorMinuto">Ritmo de cada câmera.</param>
/// <param name="TombadasPercentual">Quantas das garrafas contadas caem em "tombadas".</param>
public sealed record OpcoesSimuladorVisao(
    int Cameras = 2,
    int IntervaloSegundos = 5,
    double GarrafasPorMinuto = 600,
    double TombadasPercentual = 1);

public sealed record CameraSimuladaDto(string Codigo, long EmPe, long Tombadas);

/// <summary>
/// Faz o papel do sistema de visão dentro do próprio backend, para testar a integração sem
/// depender do outro lado: manda leituras como ele mandaria, zera quando o SmartLine pede (com
/// a última leitura antes, como o contrato exige) e entrega uma imagem de teste. Só existe
/// enquanto o Desenvolvedor o mantém ligado.
/// </summary>
public sealed class SimuladorVisao : IDisposable
{
    /// <summary>Os equipamentos simulados se chamam SIM-VISAO-01, SIM-VISAO-02…</summary>
    public const string PrefixoCodigo = "SIM-VISAO-";
    public const int MaximoCameras = 9;

    private sealed class Camera(string codigo)
    {
        public string Codigo { get; } = codigo;
        public long EmPe { get; set; }
        public long Tombadas { get; set; }
        public double RestoGarrafas { get; set; }
        public double RestoTombadas { get; set; }
    }

    private readonly object _trava = new();
    private readonly TimeProvider _tempo;
    private readonly List<Camera> _cameras = [];
    private OpcoesSimuladorVisao? _opcoes;
    private DateTime? _ligadoEm;
    private string? _chave;
    private CancellationTokenSource? _parar;

    public SimuladorVisao(TimeProvider tempo)
    {
        _tempo = tempo;
    }

    /// <summary>Para onde vão as leituras: o mesmo recebimento que atende o sistema de visão real.</summary>
    public Func<LoteLeiturasVisao, CancellationToken, Task>? Entregar { get; set; }

    /// <summary>Avisos para o log (ligou, desligou, falha ao entregar).</summary>
    public event Action<string>? Mensagem;

    public bool Ligado { get { lock (_trava) return _opcoes is not null; } }
    public OpcoesSimuladorVisao? Opcoes { get { lock (_trava) return _opcoes; } }
    public DateTime? LigadoEm { get { lock (_trava) return _ligadoEm; } }

    /// <summary>A chave que o SmartLine precisa mandar para falar com o simulador; muda a cada vez que ele é ligado.</summary>
    public string? Chave { get { lock (_trava) return _chave; } }

    public static string Codigo(int numero) => $"{PrefixoCodigo}{numero:00}";

    /// <summary>Texto para a tela se as opções não servem; nulo se servem.</summary>
    public static string? Conferir(OpcoesSimuladorVisao opcoes)
    {
        if (opcoes.Cameras is < 1 or > MaximoCameras)
            return $"Escolha de 1 a {MaximoCameras} câmeras.";
        if (opcoes.IntervaloSegundos is < 1 or > 3600)
            return "O intervalo entre leituras vai de 1 segundo a 1 hora.";
        if (!(opcoes.GarrafasPorMinuto is >= 0 and <= 200_000))
            return "O ritmo vai de 0 a 200.000 garrafas por minuto.";
        if (!(opcoes.TombadasPercentual is >= 0 and <= 100))
            return "O percentual de tombadas vai de 0 a 100.";
        return null;
    }

    /// <summary>Liga (se já estava ligado, recomeça do zero). Devolve os códigos das câmeras.</summary>
    /// <param name="comRelogio">Falso nos testes, que avançam o tempo com <see cref="AvancarAsync"/>.</param>
    public IReadOnlyList<string> Ligar(OpcoesSimuladorVisao opcoes, bool comRelogio = true)
    {
        if (Conferir(opcoes) is { } erro)
            throw new ArgumentException(erro, nameof(opcoes));

        Desligar();

        List<string> codigos;
        CancellationToken parar;
        lock (_trava)
        {
            for (var numero = 1; numero <= opcoes.Cameras; numero++)
                _cameras.Add(new Camera(Codigo(numero)));
            _opcoes = opcoes;
            _ligadoEm = _tempo.GetUtcNow().UtcDateTime;
            _chave = ChaveDeApi.Gerar();
            _parar = new CancellationTokenSource();
            parar = _parar.Token;
            codigos = _cameras.Select(c => c.Codigo).ToList();
        }

        if (comRelogio)
            _ = Task.Run(() => LacoAsync(TimeSpan.FromSeconds(opcoes.IntervaloSegundos), parar), CancellationToken.None);

        Mensagem?.Invoke($"Simulador do sistema de visão ligado: {opcoes.Cameras} câmera(s), uma leitura a cada {opcoes.IntervaloSegundos} s.");
        return codigos;
    }

    public void Desligar()
    {
        CancellationTokenSource? parar;
        lock (_trava)
        {
            if (_opcoes is null)
                return;
            parar = _parar;
            _parar = null;
            _opcoes = null;
            _ligadoEm = null;
            _chave = null;
            _cameras.Clear();
        }

        parar?.Cancel();
        parar?.Dispose();
        Mensagem?.Invoke("Simulador do sistema de visão desligado.");
    }

    public IReadOnlyList<CameraSimuladaDto> Cameras()
    {
        lock (_trava)
            return _cameras.Select(c => new CameraSimuladaDto(c.Codigo, c.EmPe, c.Tombadas)).ToList();
    }

    /// <summary>
    /// Passa o tempo: cada câmera conta as garrafas daquele intervalo e manda uma leitura com
    /// os acumulados. É o que o relógio do simulador chama a cada intervalo.
    /// </summary>
    public async Task AvancarAsync(TimeSpan decorrido, CancellationToken cancellationToken = default)
    {
        List<LeituraVisaoRecebida> leituras;
        lock (_trava)
        {
            if (_opcoes is not { } opcoes)
                return;

            foreach (var camera in _cameras)
            {
                var garrafas = opcoes.GarrafasPorMinuto * decorrido.TotalSeconds / 60 + camera.RestoGarrafas;
                var inteiras = (long)Math.Floor(garrafas);
                camera.RestoGarrafas = garrafas - inteiras;

                // Cada garrafa cai em um tipo só: as tombadas saem do total, o resto fica em pé.
                var tombadas = inteiras * opcoes.TombadasPercentual / 100 + camera.RestoTombadas;
                var tombadasInteiras = Math.Min(inteiras, (long)Math.Floor(tombadas));
                camera.RestoTombadas = tombadas - tombadasInteiras;

                camera.Tombadas += tombadasInteiras;
                camera.EmPe += inteiras - tombadasInteiras;
            }

            leituras = _cameras.Select(Leitura).ToList();
        }

        await EntregarAsync(leituras, cancellationToken);
    }

    /// <summary>
    /// O comando de zerar do contrato: manda uma última leitura com os valores finais e só
    /// então zera. Nulo se a câmera não existe (ou o simulador está desligado).
    /// </summary>
    public async Task<CameraSimuladaDto?> ZerarAsync(string codigo, CancellationToken cancellationToken = default)
    {
        LeituraVisaoRecebida ultima;
        lock (_trava)
        {
            var camera = _cameras.FirstOrDefault(c => string.Equals(c.Codigo, codigo?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (camera is null)
                return null;

            ultima = Leitura(camera);
            camera.EmPe = 0;
            camera.Tombadas = 0;
            camera.RestoGarrafas = 0;
            camera.RestoTombadas = 0;
            codigo = camera.Codigo;
        }

        await EntregarAsync([ultima], cancellationToken);
        return new CameraSimuladaDto(codigo, 0, 0);
    }

    public void Dispose() => Desligar();

    // ── Apoio ───────────────────────────────────────────────────────

    private async Task LacoAsync(TimeSpan intervalo, CancellationToken parar)
    {
        try
        {
            using var relogio = new PeriodicTimer(intervalo);
            while (await relogio.WaitForNextTickAsync(parar))
                await AvancarAsync(intervalo, parar);
        }
        catch (OperationCanceledException)
        {
            // Desligado.
        }
    }

    /// <summary>A leitura como o sistema de visão a mandaria, com o horário de agora em UTC.</summary>
    private LeituraVisaoRecebida Leitura(Camera camera) => new(
        Guid.NewGuid().ToString(),
        camera.Codigo,
        _tempo.GetUtcNow().UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
        new Dictionary<string, JsonElement>
        {
            ["em_pe"] = JsonSerializer.SerializeToElement(camera.EmPe),
            ["tombadas"] = JsonSerializer.SerializeToElement(camera.Tombadas)
        });

    private async Task EntregarAsync(IReadOnlyList<LeituraVisaoRecebida> leituras, CancellationToken cancellationToken)
    {
        if (Entregar is not { } entregar || leituras.Count == 0)
            return;

        try
        {
            await entregar(new LoteLeiturasVisao(leituras), cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // O simulador não pode cair por causa de uma entrega: a próxima leitura traz os acumulados.
            Mensagem?.Invoke($"Simulador do sistema de visão: falha ao entregar {leituras.Count} leitura(s): {ex.Message}");
        }
    }
}
