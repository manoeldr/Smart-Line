using System.Net;
using System.Net.Sockets;
using SmartLine.Core.Plc;
using SmartLine.Plc.S7;
using SmartLine.Plc.Simulacao;

namespace SmartLine.Tests.Plc;

/// <summary>
/// As fontes de leitura do Modo Automático. Da <see cref="FonteS7"/> só dá para provar aqui o
/// que não precisa de PLC: a validação e a tradução da falha de conexão.
/// </summary>
public class FontesPlcTests
{
    private static readonly TabelaPlc Tabela = new(
        "Teste",
        LeituraStatusPlc.PorBit,
        [new PontoPlc(DadoPlc.Status, TipoDadoPlc.UDInt, 8)],
        [new StatusPlc(128, "Operando", ContaComoPlc.Rodando)]);

    private static AmostraPlc Amostra(long status) =>
        new() { TimestampUtc = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc), Status = status };

    // ---------------------------------------------------------------
    // FonteRoteiro
    // ---------------------------------------------------------------

    [Fact]
    public async Task Roteiro_DevolveOsPassosNaOrdem_EDepoisFalha()
    {
        await using var fonte = new FonteRoteiro().Responde(Amostra(128)).Falha("cabo solto").Responde(Amostra(8));

        Assert.Equal(128, (await fonte.LerAsync()).Status);
        var erro = await Assert.ThrowsAsync<PlcIndisponivelException>(() => fonte.LerAsync());
        Assert.Contains("cabo solto", erro.Message);
        Assert.Equal(8, (await fonte.LerAsync()).Status);

        await Assert.ThrowsAsync<PlcIndisponivelException>(() => fonte.LerAsync()); // roteiro esgotado
        Assert.Equal(4, fonte.Leituras);
    }

    [Fact]
    public async Task Roteiro_Descartado_NaoLeMais()
    {
        var fonte = new FonteRoteiro().Responde(Amostra(128));
        await fonte.DisposeAsync();

        Assert.True(fonte.Descartada);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => fonte.LerAsync());
    }

    // ---------------------------------------------------------------
    // FonteS7 (sem PLC)
    // ---------------------------------------------------------------

    [Fact]
    public void S7_CriarNaoConecta()
    {
        // IP que não existe: se o construtor tentasse conectar, este teste travaria ou falharia.
        var fonte = new FonteS7(new ConexaoPlc("192.0.2.1", 15000), Tabela);

        Assert.Equal("192.0.2.1:102 DB15000", fonte.Descricao);
    }

    [Theory]
    [InlineData("", 15000, "S71500")]
    [InlineData("192.168.10.50", 0, "S71500")]
    [InlineData("192.168.10.50", 15000, "S7-1500")]
    [InlineData("192.168.10.50", 15000, "")]
    public void S7_ConexaoInvalida_Rejeita(string ip, int db, string cpu)
    {
        Assert.Throws<ArgumentException>(() => new FonteS7(new ConexaoPlc(ip, db, Cpu: cpu), Tabela));
    }

    [Theory]
    [InlineData("S71500")]
    [InlineData("s71200")]
    [InlineData("S7300")]
    [InlineData("S7400")]
    public void S7_AceitaOsModelosDeCpuDaTela(string cpu)
    {
        _ = new FonteS7(new ConexaoPlc("192.168.10.50", 15000, Cpu: cpu), Tabela);
    }

    /// <summary>
    /// Ninguém escutando na porta: a falha tem de chegar como PlcIndisponivelException, que é o
    /// que o coletor entende como "sem comunicação" — e a fonte continua valendo para tentar de novo.
    /// </summary>
    [Fact]
    public async Task S7_SemNinguemNaPorta_FalhaComoPlcIndisponivel_EPodeTentarDeNovo()
    {
        await using var fonte = new FonteS7(new ConexaoPlc("127.0.0.1", 15000, Porta: PortaFechada()), Tabela);

        var erro = await Assert.ThrowsAsync<PlcIndisponivelException>(() => fonte.LerAsync());
        Assert.Contains("DB15000", erro.Origem);

        await Assert.ThrowsAsync<PlcIndisponivelException>(() => fonte.LerAsync());
    }

    [Fact]
    public async Task S7_Descartada_NaoLeMais()
    {
        var fonte = new FonteS7(new ConexaoPlc("192.168.10.50", 15000), Tabela);
        await fonte.DisposeAsync();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => fonte.LerAsync());
    }

    /// <summary>Uma porta local que acabou de ser liberada: conectar nela é recusado na hora.</summary>
    private static int PortaFechada()
    {
        var escuta = new TcpListener(IPAddress.Loopback, 0);
        escuta.Start();
        var porta = ((IPEndPoint)escuta.LocalEndpoint).Port;
        escuta.Stop();
        return porta;
    }
}
