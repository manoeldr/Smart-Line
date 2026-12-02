using SmartLine.Core.Plc;

namespace SmartLine.Tests.Plc;

/// <summary>A cópia da tabela e da conexão que a medição automática guarda em JSON.</summary>
public class ConfiguracaoPlcGravadaTests
{
    private static readonly Guid MotivoFalta = Guid.NewGuid();

    private static readonly TabelaPlc Tabela = new(
        "Paletizadora",
        LeituraStatusPlc.PorBit,
        [
            new PontoPlc(DadoPlc.Status, TipoDadoPlc.UDInt, 8),
            new PontoPlc(DadoPlc.ContadorProducao, TipoDadoPlc.UDInt, 52),
            new PontoPlc(DadoPlc.VelocidadeAtual, TipoDadoPlc.Real, 12)
        ],
        [
            new StatusPlc(8, "Falta de produto", ContaComoPlc.ParadaExterna),
            new StatusPlc(128, "Operando", ContaComoPlc.Rodando)
        ]);

    private static readonly ConexaoPlc Conexao = new("192.168.10.50", 15000);

    private static ConfiguracaoPlcGravada Gravada() =>
        ConfiguracaoPlcGravada.De(Tabela, Conexao, 1200, new Dictionary<long, Guid> { [8] = MotivoFalta });

    [Fact]
    public void IdaEVoltaPeloJson_NaoPerdeNada()
    {
        var original = Gravada();

        var lida = ConfiguracaoPlcGravada.DeJson(original.ParaJson());

        Assert.Equal(original.Conexao, lida.Conexao);
        Assert.Equal(1200, lida.Multiplicador);
        Assert.Equal("Paletizadora", lida.NomeTabela);
        Assert.Equal(LeituraStatusPlc.PorBit, lida.LeituraStatus);
        Assert.Equal(original.Pontos, lida.Pontos);
        Assert.Equal(original.Status, lida.Status);
    }

    [Fact]
    public void Json_GuardaOsEnumsPeloNome()
    {
        var json = Gravada().ParaJson();

        Assert.Contains("\"PorBit\"", json);
        Assert.Contains("\"UDInt\"", json);
        Assert.Contains("\"ParadaExterna\"", json);
        Assert.Contains("\"numeroDb\":15000", json);
    }

    [Fact]
    public void Conexao_TemOsPadroesDoS71500()
    {
        Assert.Equal((0, 1, "S71500", 102, false), (Conexao.Rack, Conexao.Slot, Conexao.Cpu, Conexao.Porta, Conexao.Simulado));
    }

    [Fact]
    public void ParaColeta_LevaTabelaMultiplicadorTemposEMotivos()
    {
        var gravada = ConfiguracaoPlcGravada.DeJson(Gravada().ParaJson());

        var coleta = gravada.ParaColeta(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90));

        Assert.Equal(1200, coleta.Multiplicador);
        Assert.Equal(TimeSpan.FromSeconds(10), coleta.TempoDeteccaoParada);
        Assert.Equal(TimeSpan.FromSeconds(90), coleta.TempoSemComunicacao);
        Assert.Equal(MotivoFalta, coleta.MotivosPorStatus[8]);
        Assert.False(coleta.MotivosPorStatus.ContainsKey(128)); // rodando não tem motivo
        Assert.Equal(52, coleta.Tabela.Ponto(DadoPlc.ContadorProducao)!.Byte);
        Assert.Equal("Falta de produto", ClassificadorStatusPlc.Classificar(coleta.Tabela, 8)!.Texto);
    }

    [Fact]
    public void TabelaComStatusSemContaComo_NaoPodeSerGravada()
    {
        var erro = Assert.Throws<ArgumentException>(() => ConfiguracaoPlcGravada.De(
            TabelaPlcPadrao.SanmartinWeihenstephan(), Conexao, 1, new Dictionary<long, Guid>()));

        Assert.Contains("Preparada", erro.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("isto não é json")]
    [InlineData("null")]
    public void JsonAusenteOuEstragado_DaErroClaro(string? json)
    {
        Assert.Throws<InvalidOperationException>(() => ConfiguracaoPlcGravada.DeJson(json));
    }
}
