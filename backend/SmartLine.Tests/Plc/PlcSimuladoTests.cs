using Microsoft.Extensions.Time.Testing;
using SmartLine.Core.Plc;
using SmartLine.Plc.Simulacao;

namespace SmartLine.Tests.Plc;

/// <summary>
/// O simulador de PLC: monta o DB como um PLC faria e a medição lê pela mesma tabela. Os testes
/// leem sempre pela <see cref="FonteSimulada"/>, que é o caminho da medição.
/// </summary>
public class PlcSimuladoTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _tempo = new(T0);
    private readonly PlcSimulado _plc;

    public PlcSimuladoTests()
    {
        _plc = new PlcSimulado(_tempo);
    }

    // Sinais das duas formas na mesma tabela: estado num número (byte 8) e um Bool (20.3).
    private static readonly TabelaPlc Tabela = new("Teste", 15000,
    [
        new LinhaPlc("Porta aberta", true, TipoDadoPlc.Bool, 20, 3, UsoPlc.ParadaInterna),
        new LinhaPlc("Falta de produto", true, TipoDadoPlc.UDInt, 8, null, UsoPlc.ParadaExterna, 8),
        new LinhaPlc("Ociosa", true, TipoDadoPlc.UDInt, 8, null, null, 32768),
        new LinhaPlc("Operando", true, TipoDadoPlc.UDInt, 8, null, UsoPlc.Rodando, 128),
        new LinhaPlc("Total de paletes", true, TipoDadoPlc.UDInt, 52, null, UsoPlc.Producao),
        new LinhaPlc("Velocidade atual", true, TipoDadoPlc.Real, 12, null, UsoPlc.VelocidadeAtual),
        new LinhaPlc("Energia", true, TipoDadoPlc.Real, 76, null, UsoPlc.SoMostrar)
    ]);

    private Task<AmostraPlc> Ler(TabelaPlc? tabela = null, int db = 15000) =>
        new FonteSimulada(_plc, new ConexaoPlc("simulador", db, Simulado: true), tabela ?? Tabela, _tempo).LerAsync();

    // ---------------------------------------------------------------
    // Montar e ler
    // ---------------------------------------------------------------

    [Fact]
    public async Task DbRecemMontado_VemZerado_SemSituacao()
    {
        _plc.Montar(Tabela);

        var amostra = await Ler();

        Assert.Null(amostra.Situacao);
        Assert.Equal(0, amostra.ContadorProducao);
        Assert.Equal(T0.UtcDateTime, amostra.TimestampUtc);
    }

    [Fact]
    public async Task DbQueNaoFoiMontado_FalhaComoPlcIndisponivel()
    {
        var erro = await Assert.ThrowsAsync<PlcIndisponivelException>(() => Ler());

        Assert.Contains("15000", erro.Message);
    }

    [Fact]
    public async Task Desligado_FalhaComoPlcIndisponivel_EVoltaAoReligar()
    {
        _plc.Montar(Tabela);
        _plc.Ligado = false;

        await Assert.ThrowsAsync<PlcIndisponivelException>(() => Ler());

        _plc.Ligado = true;
        Assert.NotNull(await Ler());
    }

    /// <summary>A medição com uma tabela que vai além do DB montado não lê lixo: falha.</summary>
    [Fact]
    public async Task TabelaMaiorQueODbMontado_Falha()
    {
        _plc.Montar(Tabela);
        var maior = new TabelaPlc("Maior", 15000, [.. Tabela.Linhas, new LinhaPlc("Horas", true, TipoDadoPlc.Real, 200, null, UsoPlc.SoMostrar)]);

        await Assert.ThrowsAsync<PlcIndisponivelException>(() => Ler(maior));
    }

    [Fact]
    public void Remover_TiraODb()
    {
        _plc.Montar(Tabela);

        Assert.True(_plc.Remover(15000));
        Assert.False(_plc.Remover(15000));
        Assert.Empty(_plc.Estado().Dbs);
    }

    // ---------------------------------------------------------------
    // Situação
    // ---------------------------------------------------------------

    [Fact]
    public async Task Situacao_PorNumero_EscreveOValorDoSinal()
    {
        _plc.Montar(Tabela);

        _plc.DefinirSituacao(15000, "operando");
        Assert.Equal("Operando", (await Ler()).Situacao!.Texto);

        _plc.DefinirSituacao(15000, "Falta de produto");
        Assert.Equal("Falta de produto", (await Ler()).Situacao!.Texto);
    }

    [Fact]
    public async Task Situacao_PorBit_LigaOBit_EDesligaOsOutrosSinais()
    {
        _plc.Montar(Tabela);
        _plc.DefinirSituacao(15000, "Operando");

        _plc.DefinirSituacao(15000, "Porta aberta");
        var amostra = await Ler();

        Assert.Equal("Porta aberta", amostra.Situacao!.Texto);
        Assert.Equal(0, amostra.Valores[3]); // a variável de estado voltou a zero

        _plc.DefinirSituacao(15000, "Operando");
        Assert.Equal("Operando", (await Ler()).Situacao!.Texto); // e o bit desligou
    }

    /// <summary>Sinal ainda "a definir": o PLC informa, mas a medição não reconhece como situação.</summary>
    [Fact]
    public async Task Situacao_DeSinalAindaSemUso_VaiParaODb_MasAMedicaoNaoReconhece()
    {
        _plc.Montar(Tabela);

        _plc.DefinirSituacao(15000, "Ociosa");
        var amostra = await Ler();

        Assert.Null(amostra.Situacao);
        Assert.Equal(32768, amostra.Valores[2]);
    }

    [Fact]
    public async Task Situacao_SemTexto_DesligaTudo()
    {
        _plc.Montar(Tabela);
        _plc.DefinirSituacao(15000, "Porta aberta");

        _plc.DefinirSituacao(15000, null);

        Assert.Null((await Ler()).Situacao);
        Assert.Null(_plc.Estado().Dbs[0].Situacao);
    }

    [Fact]
    public void Situacao_QueNaoESinalDaTabela_ERecusada()
    {
        _plc.Montar(Tabela);

        Assert.Throws<ArgumentException>(() => _plc.DefinirSituacao(15000, "Energia"));
        Assert.Throws<ArgumentException>(() => _plc.DefinirSituacao(15000, "Não existe"));
        Assert.Throws<ArgumentException>(() => _plc.DefinirSituacao(99, "Operando"));
    }

    // ---------------------------------------------------------------
    // Contador
    // ---------------------------------------------------------------

    [Fact]
    public async Task Rodando_OContadorSobeNoRitmo()
    {
        _plc.Montar(Tabela);
        _plc.DefinirRitmo(15000, 120); // 2 por minuto
        _plc.DefinirSituacao(15000, "Operando");

        _tempo.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(10, (await Ler()).ContadorProducao);

        _tempo.Advance(TimeSpan.FromSeconds(45)); // 1,5: a meia unidade fica guardada
        Assert.Equal(11, (await Ler()).ContadorProducao);

        _tempo.Advance(TimeSpan.FromSeconds(15));
        Assert.Equal(12, (await Ler()).ContadorProducao);
    }

    [Fact]
    public async Task Parada_OContadorNaoSobe()
    {
        _plc.Montar(Tabela);
        _plc.DefinirRitmo(15000, 120);
        _plc.DefinirSituacao(15000, "Operando");
        _tempo.Advance(TimeSpan.FromMinutes(1));

        _plc.DefinirSituacao(15000, "Falta de produto"); // os 2 do primeiro minuto já contaram
        _tempo.Advance(TimeSpan.FromMinutes(10));

        Assert.Equal(2, (await Ler()).ContadorProducao);
    }

    /// <summary>Simulador desligado não produz: ao religar, o contador segue de onde estava.</summary>
    [Fact]
    public async Task Desligado_OTempoNaoConta()
    {
        _plc.Montar(Tabela);
        _plc.DefinirRitmo(15000, 60);
        _plc.DefinirSituacao(15000, "Operando");
        _tempo.Advance(TimeSpan.FromMinutes(3));

        _plc.Ligado = false;
        _tempo.Advance(TimeSpan.FromHours(1));
        _plc.Ligado = true;
        _tempo.Advance(TimeSpan.FromMinutes(2));

        Assert.Equal(5, (await Ler()).ContadorProducao);
    }

    // ---------------------------------------------------------------
    // Valores
    // ---------------------------------------------------------------

    [Fact]
    public async Task Valor_EEscritoNoEnderecoENoTipoDaLinha()
    {
        _plc.Montar(Tabela);

        _plc.DefinirValor(15000, "Total de paletes", 4_000_000_000);
        _plc.DefinirValor(15000, "velocidade atual", 18.5);
        _plc.DefinirValor(15000, "Energia", 123.25);
        var amostra = await Ler();

        Assert.Equal(4_000_000_000L, amostra.ContadorProducao);
        Assert.Equal(18.5, amostra.VelocidadeAtual);
        Assert.Equal(123.25, amostra.Valores[6]);
    }

    [Fact]
    public void Valor_QueNaoCabeOuDeSinal_ERecusado()
    {
        _plc.Montar(Tabela);

        Assert.Throws<ArgumentException>(() => _plc.DefinirValor(15000, "Total de paletes", -1));
        Assert.Throws<ArgumentException>(() => _plc.DefinirValor(15000, "Operando", 128));
        Assert.Throws<ArgumentException>(() => _plc.DefinirValor(15000, "Não existe", 1));
        Assert.Throws<ArgumentException>(() => _plc.DefinirRitmo(15000, -1));
    }

    [Fact]
    public void Estado_TrazCadaLinhaComOValorAtual()
    {
        _plc.Montar(Tabela);
        _plc.DefinirSituacao(15000, "Operando");
        _plc.DefinirRitmo(15000, 20);
        _plc.DefinirValor(15000, "Energia", 7);

        var estado = _plc.Estado();
        var db = Assert.Single(estado.Dbs);

        Assert.True(estado.Ligado);
        Assert.Equal((15000, "Teste", "Operando", 20d), (db.NumeroDb, db.NomeTabela, db.Situacao, db.RitmoPorHora));
        Assert.Equal(7, db.Linhas.Single(l => l.Linha.Texto == "Energia").Valor);
        Assert.Equal(128, db.Linhas.Single(l => l.Linha.Texto == "Operando").Valor);
    }

    /// <summary>A tabela padrão inteira, do jeito que o Desenvolvedor vai usar.</summary>
    [Fact]
    public async Task TabelaPadrao_SimulaCadaEstadoDoBloco()
    {
        var padrao = TabelaPlcPadrao.SanmartinWeihenstephan();
        _plc.Montar(padrao);

        foreach (var linha in padrao.Linhas.Where(l => l.EhSituacao))
        {
            _plc.DefinirSituacao(15000, linha.Texto);
            Assert.Equal(linha.Texto, (await Ler(padrao)).Situacao!.Texto);
        }
    }
}
