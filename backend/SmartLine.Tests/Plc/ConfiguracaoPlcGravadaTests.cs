using SmartLine.Core.Plc;

namespace SmartLine.Tests.Plc;

/// <summary>A cópia da tabela e da conexão que a medição automática guarda em JSON.</summary>
public class ConfiguracaoPlcGravadaTests
{
    private static readonly Guid MotivoFalta = Guid.NewGuid();

    private static readonly TabelaPlc Tabela = new(
        "Paletizadora",
        15000,
        [
            new LinhaPlc("Falta de produto", true, TipoDadoPlc.Bool, 11, 3, UsoPlc.ParadaExterna),
            new LinhaPlc("Operando", true, TipoDadoPlc.UDInt, 8, null, UsoPlc.Rodando, 128),
            new LinhaPlc("Total de paletes", true, TipoDadoPlc.UDInt, 52, null, UsoPlc.Producao),
            new LinhaPlc("Velocidade atual", true, TipoDadoPlc.Real, 12, null, UsoPlc.VelocidadeAtual),
            new LinhaPlc("Consumo de água", false, TipoDadoPlc.Real, 60, null, UsoPlc.SoMostrar)
        ]);

    private static readonly ConexaoPlc Conexao = new("192.168.10.50", 15000);

    private static ConfiguracaoPlcGravada Gravada() =>
        ConfiguracaoPlcGravada.De(Tabela, Conexao, 1200, new Dictionary<string, Guid> { ["Falta de produto"] = MotivoFalta });

    [Fact]
    public void IdaEVoltaPeloJson_NaoPerdeNada()
    {
        var original = Gravada();

        var lida = ConfiguracaoPlcGravada.DeJson(original.ParaJson());

        Assert.Equal(original.Conexao, lida.Conexao);
        Assert.Equal(1200, lida.Multiplicador);
        Assert.Equal("Paletizadora", lida.NomeTabela);
        Assert.Equal(original.Linhas, lida.Linhas);
        Assert.Equal(5, lida.Linhas.Count);
        Assert.Equal(128, lida.Linhas[1].Valor);
        Assert.Null(lida.Linhas[0].Valor);
    }

    [Fact]
    public void Json_GuardaOsEnumsPeloNome()
    {
        var json = Gravada().ParaJson();

        Assert.Contains("\"UDInt\"", json);
        Assert.Contains("\"SoMostrar\"", json);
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
        Assert.Equal(MotivoFalta, coleta.MotivosPorLinha["falta de produto"]); // sem diferenciar maiúsculas
        Assert.False(coleta.MotivosPorLinha.ContainsKey("Operando")); // rodando não tem motivo
        Assert.Equal(52, coleta.Tabela.Linha(UsoPlc.Producao)!.Byte);
        Assert.Equal(15000, coleta.Tabela.NumeroDb);
        Assert.Equal(Tabela.Linhas, coleta.Tabela.Linhas);
    }

    [Fact]
    public void TabelaComLinhaSemUsarComo_NaoPodeSerGravada()
    {
        var erro = Assert.Throws<ArgumentException>(() => ConfiguracaoPlcGravada.De(
            TabelaPlcPadrao.SanmartinWeihenstephan(), Conexao, 1, new Dictionary<string, Guid>()));

        Assert.Contains("Preparada", erro.Message);
    }

    [Fact]
    public void CampoDaMaquina_DaLinhaSoMostrar_VaiEVoltaPeloJson()
    {
        var campo = Guid.NewGuid();
        var gravada = ConfiguracaoPlcGravada.De(
            Tabela, Conexao, 1, new Dictionary<string, Guid>(), new Dictionary<string, Guid> { ["Consumo de água"] = campo });

        var coleta = ConfiguracaoPlcGravada.DeJson(gravada.ParaJson()).ParaColeta(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90));

        Assert.Equal(campo, coleta.CamposPorLinha["CONSUMO DE ÁGUA"]);
        Assert.Single(coleta.CamposPorLinha);
    }

    /// <summary>O DB ajustado ao iniciar é o que vale na medição, não o do cadastro.</summary>
    [Fact]
    public void DbDaConexao_EODaTabelaDaMedicao()
    {
        var gravada = ConfiguracaoPlcGravada.De(Tabela, Conexao with { NumeroDb = 15010 }, 1, new Dictionary<string, Guid>());

        Assert.Equal(15010, gravada.Tabela().NumeroDb);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("isto não é json")]
    [InlineData("null")]
    [InlineData("{}")]
    // Formato de 02/12/2026 (duas listas), que ficou em medições de teste já finalizadas.
    [InlineData("{\"conexao\":{\"ip\":\"10.0.0.1\",\"numeroDb\":15000},\"multiplicador\":1,\"nomeTabela\":\"x\",\"leituraStatus\":\"PorBit\",\"pontos\":[],\"status\":[]}")]
    public void JsonAusenteEstragadoOuDoFormatoAntigo_DaErroClaro(string? json)
    {
        Assert.Throws<InvalidOperationException>(() => ConfiguracaoPlcGravada.DeJson(json));
    }
}
