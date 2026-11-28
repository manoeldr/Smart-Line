using Microsoft.Extensions.Time.Testing;
using SmartLine.Integracoes.Simulacao;
using SmartLine.Integracoes.Visao;

namespace SmartLine.Tests.Integracoes;

/// <summary>
/// O sistema de visão simulado, sem o relógio dele: o teste avança o tempo. Duas câmeras a
/// 600 garrafas/min com 1% de tombadas — 50 garrafas a cada 5 segundos, uma tombada a cada 10.
/// </summary>
public class SimuladorVisaoTests : IDisposable
{
    private static readonly DateTimeOffset Agora = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Intervalo = TimeSpan.FromSeconds(5);

    private readonly FakeTimeProvider _tempo = new(Agora);
    private readonly SimuladorVisao _simulador;
    private readonly List<LoteLeiturasVisao> _lotes = [];
    private readonly List<string> _mensagens = [];

    public SimuladorVisaoTests()
    {
        _simulador = new SimuladorVisao(_tempo)
        {
            Entregar = (lote, _) =>
            {
                _lotes.Add(lote);
                return Task.CompletedTask;
            }
        };
        _simulador.Mensagem += _mensagens.Add;
    }

    public void Dispose() => _simulador.Dispose();

    private IReadOnlyList<string> Ligar(int cameras = 2) =>
        _simulador.Ligar(new OpcoesSimuladorVisao(cameras, 5, 600, 1), comRelogio: false);

    [Fact]
    public void Ligar_CriaAsCamerasZeradas_ComChaveNova()
    {
        var codigos = Ligar();
        var primeiraChave = _simulador.Chave;

        Assert.Equal(new[] { "SIM-VISAO-01", "SIM-VISAO-02" }, codigos);
        Assert.True(_simulador.Ligado);
        Assert.Equal(Agora.UtcDateTime, _simulador.LigadoEm);
        Assert.StartsWith("sls_", primeiraChave);
        Assert.All(_simulador.Cameras(), c => Assert.Equal((0L, 0L), (c.EmPe, c.Tombadas)));

        Ligar();
        Assert.NotEqual(primeiraChave, _simulador.Chave);
    }

    [Fact]
    public async Task Avancar_AcumulaEEntregaLeiturasQueORecebimentoAceita()
    {
        Ligar();

        await _simulador.AvancarAsync(Intervalo);
        await _simulador.AvancarAsync(Intervalo);

        Assert.Equal(2, _lotes.Count);
        Assert.All(_simulador.Cameras(), c => Assert.Equal((99L, 1L), (c.EmPe, c.Tombadas)));

        var primeiro = _lotes[0].Leituras!;
        Assert.Equal(new[] { "SIM-VISAO-01", "SIM-VISAO-02" }, primeiro.Select(l => l!.Equipamento));
        var (leitura, motivo) = ValidadorLeituraVisao.Validar(primeiro[0], _tempo.GetUtcNow());
        Assert.Null(motivo);
        Assert.Equal("{\"em_pe\":50,\"tombadas\":0}", leitura!.ContadoresJson);
        Assert.Equal(Agora.UtcDateTime, leitura.HorarioUtc);

        var (segunda, _) = ValidadorLeituraVisao.Validar(_lotes[1].Leituras![0], _tempo.GetUtcNow());
        Assert.Equal("{\"em_pe\":99,\"tombadas\":1}", segunda!.ContadoresJson);
        // Cada leitura tem o seu id: é ele que impede a duplicação no reenvio.
        Assert.Equal(4, _lotes.SelectMany(l => l.Leituras!).Select(l => l!.Id).Distinct().Count());
    }

    [Fact]
    public async Task Zerar_MandaAUltimaLeituraComOsValoresFinais_ESoEntaoZera()
    {
        Ligar();
        await _simulador.AvancarAsync(Intervalo);
        await _simulador.AvancarAsync(Intervalo);
        _lotes.Clear();

        var zerada = await _simulador.ZerarAsync("sim-visao-01");

        Assert.Equal(new CameraSimuladaDto("SIM-VISAO-01", 0, 0), zerada);
        var ultima = Assert.Single(Assert.Single(_lotes).Leituras!);
        var (leitura, _) = ValidadorLeituraVisao.Validar(ultima, _tempo.GetUtcNow());
        Assert.Equal("SIM-VISAO-01", leitura!.Equipamento);
        Assert.Equal("{\"em_pe\":99,\"tombadas\":1}", leitura.ContadoresJson);
        // Só a câmera pedida zera.
        Assert.Equal(
            new[] { new CameraSimuladaDto("SIM-VISAO-01", 0, 0), new CameraSimuladaDto("SIM-VISAO-02", 99, 1) },
            _simulador.Cameras());

        await _simulador.AvancarAsync(Intervalo);
        Assert.Equal(50L, _simulador.Cameras()[0].EmPe);
    }

    [Fact]
    public async Task Zerar_CameraQueNaoExiste_OuSimuladorDesligado_Nulo()
    {
        Assert.Null(await _simulador.ZerarAsync("SIM-VISAO-01"));

        Ligar(cameras: 1);

        Assert.Null(await _simulador.ZerarAsync("SIM-VISAO-02"));
        Assert.Empty(_lotes);
    }

    [Fact]
    public async Task Desligar_ApagaTudo_ENaoMandaMaisNada()
    {
        Ligar();
        _simulador.Desligar();

        await _simulador.AvancarAsync(Intervalo);

        Assert.False(_simulador.Ligado);
        Assert.Null(_simulador.Chave);
        Assert.Null(_simulador.Opcoes);
        Assert.Empty(_simulador.Cameras());
        Assert.Empty(_lotes);
    }

    [Fact]
    public async Task EntregaQueFalha_NaoDerrubaOSimulador_EVaiParaOLog()
    {
        _simulador.Entregar = (_, _) => throw new InvalidOperationException("banco ocupado");
        Ligar();

        await _simulador.AvancarAsync(Intervalo);

        Assert.Equal(50L, _simulador.Cameras()[0].EmPe);
        Assert.Contains(_mensagens, m => m.Contains("falha ao entregar") && m.Contains("banco ocupado"));
    }

    [Theory]
    [InlineData(0, 5, 600d, 1d, "câmeras")]
    [InlineData(10, 5, 600d, 1d, "câmeras")]
    [InlineData(2, 0, 600d, 1d, "intervalo")]
    [InlineData(2, 5, -1d, 1d, "ritmo")]
    [InlineData(2, 5, 600d, 101d, "percentual")]
    public void OpcoesForaDoLimite_SaoRecusadas(int cameras, int intervalo, double ritmo, double tombadas, string erro)
    {
        var opcoes = new OpcoesSimuladorVisao(cameras, intervalo, ritmo, tombadas);

        Assert.Contains(erro, SimuladorVisao.Conferir(opcoes));
        Assert.Throws<ArgumentException>(() => _simulador.Ligar(opcoes, comRelogio: false));
        Assert.False(_simulador.Ligado);
    }

    [Fact]
    public void Quadros_SaoDozeJpeg_EAImagemAnda()
    {
        Assert.Equal(12, QuadrosSimulados.Todos.Count);
        Assert.All(QuadrosSimulados.Todos, q => Assert.True(q[0] == 0xFF && q[1] == 0xD8, "não começa como um JPEG"));

        var agora = DateTimeOffset.UnixEpoch;
        Assert.Same(QuadrosSimulados.Todos[0], QuadrosSimulados.Em(agora));
        Assert.Same(QuadrosSimulados.Todos[1], QuadrosSimulados.Em(agora.AddMilliseconds(170)));
        Assert.Same(QuadrosSimulados.Em(agora), QuadrosSimulados.Em(agora.AddSeconds(2)));
    }
}
