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
        _plc = new PlcSimulado(_tempo, new Random(7)); // semente fixa: o automático repete a mesma sequência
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

    private const string Clp = "PLC 1";

    private Task<AmostraPlc> Ler(TabelaPlc? tabela = null, int db = 15000, string plc = Clp) =>
        new FonteSimulada(_plc, new ConexaoPlc(plc, db, Simulado: true), tabela ?? Tabela, _tempo).LerAsync();

    /// <summary>O primeiro DB do primeiro PLC, como a tela vê.</summary>
    private EstadoDbSimulado Db0() => _plc.Estado().Plcs[0].Dbs[0];

    // ---------------------------------------------------------------
    // Montar e ler
    // ---------------------------------------------------------------

    [Fact]
    public async Task DbRecemMontado_VemZerado_SemSituacao()
    {
        _plc.Montar(Clp, Tabela);

        var amostra = await Ler();

        Assert.Null(amostra.Situacao);
        Assert.Equal(0, amostra.ContadorProducao);
        Assert.Equal(T0.UtcDateTime, amostra.TimestampUtc);
    }

    [Fact]
    public async Task DbQueNaoFoiMontado_FalhaComoPlcIndisponivel()
    {
        // Nem o PLC existe ainda...
        Assert.Contains("PLC 1", (await Assert.ThrowsAsync<PlcIndisponivelException>(() => Ler())).Message);

        // ...e, existindo, não tem aquele DB.
        _plc.Montar(Clp, Tabela);
        var erro = await Assert.ThrowsAsync<PlcIndisponivelException>(() => Ler(db: 15009));
        Assert.Contains("15009", erro.Message);
    }

    [Fact]
    public async Task Desligado_FalhaComoPlcIndisponivel_EVoltaAoReligar()
    {
        _plc.Montar(Clp, Tabela);
        _plc.DefinirLigado(Clp, false);

        await Assert.ThrowsAsync<PlcIndisponivelException>(() => Ler());

        _plc.DefinirLigado(Clp, true);
        Assert.NotNull(await Ler());
    }

    /// <summary>A medição com uma tabela que vai além do DB montado não lê lixo: falha.</summary>
    [Fact]
    public async Task TabelaMaiorQueODbMontado_Falha()
    {
        _plc.Montar(Clp, Tabela);
        var maior = new TabelaPlc("Maior", 15000, [.. Tabela.Linhas, new LinhaPlc("Horas", true, TipoDadoPlc.Real, 200, null, UsoPlc.SoMostrar)]);

        await Assert.ThrowsAsync<PlcIndisponivelException>(() => Ler(maior));
    }

    [Fact]
    public void Remover_TiraODb()
    {
        _plc.Montar(Clp, Tabela);

        Assert.True(_plc.Remover(Clp, 15000));
        Assert.False(_plc.Remover(Clp, 15000));
        Assert.Empty(_plc.Estado().Plcs); // sem DB, o PLC deixa de existir
    }

    // ---------------------------------------------------------------
    // Vários PLCs
    // ---------------------------------------------------------------

    /// <summary>Duas máquinas, cada uma com o seu PLC e o mesmo número de DB, como na fábrica.</summary>
    [Fact]
    public async Task DoisPlcs_ComOMesmoDb_SaoIndependentes()
    {
        _plc.Montar("PLC 1", Tabela);
        _plc.Montar("PLC 2", Tabela);
        _plc.DefinirRitmo("PLC 1", 15000, 60);
        _plc.DefinirRitmo("PLC 2", 15000, 120);
        _plc.DefinirSituacao("PLC 1", 15000, "Operando");
        _plc.DefinirSituacao("PLC 2", 15000, "Operando");
        _tempo.Advance(TimeSpan.FromMinutes(1));
        _plc.DefinirSituacao("PLC 2", 15000, "Falta de produto");
        _tempo.Advance(TimeSpan.FromMinutes(4));

        var um = await Ler(plc: "PLC 1");
        var dois = await Ler(plc: "PLC 2");

        Assert.Equal(("Operando", 5L), (um.Situacao!.Texto, um.ContadorProducao!.Value));
        Assert.Equal(("Falta de produto", 2L), (dois.Situacao!.Texto, dois.ContadorProducao!.Value));
        Assert.Equal(new[] { "PLC 1", "PLC 2" }, _plc.Estado().Plcs.Select(p => p.Nome));
    }

    [Fact]
    public async Task DesligarUmPlc_NaoDerrubaOOutro()
    {
        _plc.Montar("PLC 1", Tabela);
        _plc.Montar("PLC 2", Tabela);

        _plc.DefinirLigado("PLC 1", false);

        await Assert.ThrowsAsync<PlcIndisponivelException>(() => Ler(plc: "PLC 1"));
        Assert.NotNull(await Ler(plc: "PLC 2"));
        Assert.Equal(new[] { false, true }, _plc.Estado().Plcs.Select(p => p.Ligado));
    }

    [Fact]
    public async Task UmPlc_PodeTerMaisDeUmDb()
    {
        var outra = new TabelaPlc("Outra", 15001, Tabela.Linhas);
        _plc.Montar(Clp, Tabela);
        _plc.Montar(Clp, outra);
        _plc.DefinirSituacao(Clp, 15001, "Porta aberta");

        Assert.Null((await Ler()).Situacao);
        Assert.Equal("Porta aberta", (await Ler(outra, 15001)).Situacao!.Texto);
        Assert.Equal(new[] { 15000, 15001 }, Assert.Single(_plc.Estado().Plcs).Dbs.Select(d => d.NumeroDb));
    }

    [Fact]
    public async Task NomeDoPlc_NaoDiferenciaMaiusculas_EPlcQueNaoExisteFalha()
    {
        _plc.Montar("PLC 1", Tabela);

        Assert.NotNull(await Ler(plc: " plc 1 "));
        var erro = await Assert.ThrowsAsync<PlcIndisponivelException>(() => Ler(plc: "PLC 9"));
        Assert.Contains("PLC 9", erro.Message);
        Assert.Throws<ArgumentException>(() => _plc.DefinirLigado("PLC 9", false));
        Assert.Throws<ArgumentException>(() => _plc.Montar("  ", Tabela));
    }

    // ---------------------------------------------------------------
    // Situação
    // ---------------------------------------------------------------

    [Fact]
    public async Task Situacao_PorNumero_EscreveOValorDoSinal()
    {
        _plc.Montar(Clp, Tabela);

        _plc.DefinirSituacao(Clp, 15000, "operando");
        Assert.Equal("Operando", (await Ler()).Situacao!.Texto);

        _plc.DefinirSituacao(Clp, 15000, "Falta de produto");
        Assert.Equal("Falta de produto", (await Ler()).Situacao!.Texto);
    }

    [Fact]
    public async Task Situacao_PorBit_LigaOBit_EDesligaOsOutrosSinais()
    {
        _plc.Montar(Clp, Tabela);
        _plc.DefinirSituacao(Clp, 15000, "Operando");

        _plc.DefinirSituacao(Clp, 15000, "Porta aberta");
        var amostra = await Ler();

        Assert.Equal("Porta aberta", amostra.Situacao!.Texto);
        Assert.Equal(0, amostra.Valores[3]); // a variável de estado voltou a zero

        _plc.DefinirSituacao(Clp, 15000, "Operando");
        Assert.Equal("Operando", (await Ler()).Situacao!.Texto); // e o bit desligou
    }

    /// <summary>Sinal ainda "a definir": o PLC informa, mas a medição não reconhece como situação.</summary>
    [Fact]
    public async Task Situacao_DeSinalAindaSemUso_VaiParaODb_MasAMedicaoNaoReconhece()
    {
        _plc.Montar(Clp, Tabela);

        _plc.DefinirSituacao(Clp, 15000, "Ociosa");
        var amostra = await Ler();

        Assert.Null(amostra.Situacao);
        Assert.Equal(32768, amostra.Valores[2]);
    }

    [Fact]
    public async Task Situacao_SemTexto_DesligaTudo()
    {
        _plc.Montar(Clp, Tabela);
        _plc.DefinirSituacao(Clp, 15000, "Porta aberta");

        _plc.DefinirSituacao(Clp, 15000, null);

        Assert.Null((await Ler()).Situacao);
        Assert.Null(Db0().Situacao);
    }

    [Fact]
    public void Situacao_QueNaoESinalDaTabela_ERecusada()
    {
        _plc.Montar(Clp, Tabela);

        Assert.Throws<ArgumentException>(() => _plc.DefinirSituacao(Clp, 15000, "Energia"));
        Assert.Throws<ArgumentException>(() => _plc.DefinirSituacao(Clp, 15000, "Não existe"));
        Assert.Throws<ArgumentException>(() => _plc.DefinirSituacao(Clp, 99, "Operando"));
    }

    // ---------------------------------------------------------------
    // Contador
    // ---------------------------------------------------------------

    [Fact]
    public async Task Rodando_OContadorSobeNoRitmo()
    {
        _plc.Montar(Clp, Tabela);
        _plc.DefinirRitmo(Clp, 15000, 120); // 2 por minuto
        _plc.DefinirSituacao(Clp, 15000, "Operando");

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
        _plc.Montar(Clp, Tabela);
        _plc.DefinirRitmo(Clp, 15000, 120);
        _plc.DefinirSituacao(Clp, 15000, "Operando");
        _tempo.Advance(TimeSpan.FromMinutes(1));

        _plc.DefinirSituacao(Clp, 15000, "Falta de produto"); // os 2 do primeiro minuto já contaram
        _tempo.Advance(TimeSpan.FromMinutes(10));

        Assert.Equal(2, (await Ler()).ContadorProducao);
    }

    /// <summary>Simulador desligado não produz: ao religar, o contador segue de onde estava.</summary>
    [Fact]
    public async Task Desligado_OTempoNaoConta()
    {
        _plc.Montar(Clp, Tabela);
        _plc.DefinirRitmo(Clp, 15000, 60);
        _plc.DefinirSituacao(Clp, 15000, "Operando");
        _tempo.Advance(TimeSpan.FromMinutes(3));

        _plc.DefinirLigado(Clp, false);
        _tempo.Advance(TimeSpan.FromHours(1));
        _plc.DefinirLigado(Clp, true);
        _tempo.Advance(TimeSpan.FromMinutes(2));

        Assert.Equal(5, (await Ler()).ContadorProducao);
    }

    // ---------------------------------------------------------------
    // Valores
    // ---------------------------------------------------------------

    [Fact]
    public async Task Valor_EEscritoNoEnderecoENoTipoDaLinha()
    {
        _plc.Montar(Clp, Tabela);

        _plc.DefinirValor(Clp, 15000, "Total de paletes", 4_000_000_000);
        _plc.DefinirValor(Clp, 15000, "velocidade atual", 18.5);
        _plc.DefinirValor(Clp, 15000, "Energia", 123.25);
        var amostra = await Ler();

        Assert.Equal(4_000_000_000L, amostra.ContadorProducao);
        Assert.Equal(18.5, amostra.VelocidadeAtual);
        Assert.Equal(123.25, amostra.Valores[6]);
    }

    [Fact]
    public void Valor_QueNaoCabeOuDeSinal_ERecusado()
    {
        _plc.Montar(Clp, Tabela);

        Assert.Throws<ArgumentException>(() => _plc.DefinirValor(Clp, 15000, "Total de paletes", -1));
        Assert.Throws<ArgumentException>(() => _plc.DefinirValor(Clp, 15000, "Operando", 128));
        Assert.Throws<ArgumentException>(() => _plc.DefinirValor(Clp, 15000, "Não existe", 1));
        Assert.Throws<ArgumentException>(() => _plc.DefinirRitmo(Clp, 15000, -1));
    }

    [Fact]
    public void Estado_TrazCadaLinhaComOValorAtual()
    {
        _plc.Montar(Clp, Tabela);
        _plc.DefinirSituacao(Clp, 15000, "Operando");
        _plc.DefinirRitmo(Clp, 15000, 20);
        _plc.DefinirValor(Clp, 15000, "Energia", 7);

        var plc = Assert.Single(_plc.Estado().Plcs);
        var db = Assert.Single(plc.Dbs);

        Assert.Equal((Clp, true), (plc.Nome, plc.Ligado));
        Assert.Equal((15000, "Teste", "Operando", 20d), (db.NumeroDb, db.NomeTabela, db.Situacao, db.RitmoPorHora));
        Assert.Equal(7, db.Linhas.Single(l => l.Linha.Texto == "Energia").Valor);
        Assert.Equal(128, db.Linhas.Single(l => l.Linha.Texto == "Operando").Valor);
    }

    // ---------------------------------------------------------------
    // Modo automático
    // ---------------------------------------------------------------

    /// <summary>A situação do DB a cada 10 s, por uma hora de relógio.</summary>
    private List<string?> UmaHoraDeSituacoes()
    {
        var vistas = new List<string?>();
        for (var i = 0; i < 360; i++)
        {
            _tempo.Advance(TimeSpan.FromSeconds(10));
            vistas.Add(Db0().Situacao);
        }

        return vistas;
    }

    /// <summary>Tamanho, em leituras, de cada sequência seguida de paradas (as completas: que começaram e terminaram dentro da hora).</summary>
    private static List<int> DuracoesDasParadas(List<string?> vistas)
    {
        var duracoes = new List<int>();
        var atual = 0;
        var comecouDentro = false;
        for (var i = 0; i < vistas.Count; i++)
        {
            if (vistas[i] != "Operando")
            {
                if (atual == 0) comecouDentro = i > 0;
                atual++;
            }
            else
            {
                if (atual > 0 && comecouDentro) duracoes.Add(atual);
                atual = 0;
            }
        }

        return duracoes;
    }

    [Fact]
    public void Automatico_ComecaRodando_EAlternaSozinhoEntreRodandoEParada()
    {
        _plc.Montar(Clp, Tabela);

        _plc.DefinirAutomatico(Clp, 15000, new AutomaticoSimulado(RodandoMedioMin: 4, ParadaMinimaMin: 1, ParadaMaximaMin: 2));
        Assert.Equal("Operando", Db0().Situacao);
        Assert.NotNull(Db0().ProximaTrocaUtc);

        var vistas = UmaHoraDeSituacoes();

        // Só sinais de parada da tabela são sorteados (a "Ociosa", sem uso, nunca).
        Assert.All(vistas, s => Assert.Contains(s, new[] { "Operando", "Porta aberta", "Falta de produto" }));

        // Rodando dura no máximo 6 min e parada no máximo 2: numa hora houve várias de cada.
        var paradas = DuracoesDasParadas(vistas);
        Assert.True(paradas.Count >= 5, $"paradas completas: {paradas.Count}");
        // Cada parada durou de 1 a 2 min (6 a 12 leituras de 10 s, com uma de folga para cada lado).
        Assert.All(paradas, d => Assert.InRange(d, 5, 13));
    }

    [Fact]
    public async Task Automatico_OContadorSoSobeNosTrechosRodando()
    {
        _plc.Montar(Clp, Tabela);
        _plc.DefinirRitmo(Clp, 15000, 3600); // 1 por segundo: o contador é o tempo rodando, em segundos
        _plc.DefinirAutomatico(Clp, 15000, new AutomaticoSimulado(4, 1, 2));

        var vistas = UmaHoraDeSituacoes();
        var contador = (await Ler()).ContadorProducao!.Value;

        var leiturasRodando = vistas.Count(s => s == "Operando");
        Assert.InRange(contador, 1, 3599);
        // Bate com o que se viu: cada leitura vale 10 s, com folga de uma leitura por troca.
        Assert.InRange(contador, leiturasRodando * 10 - 400, leiturasRodando * 10 + 400);
    }

    /// <summary>Uma hora sem ninguém ler: ao ler, as trocas vencidas são aplicadas na ordem, não de uma vez só.</summary>
    [Fact]
    public async Task Automatico_SemLeitura_PoeEmDiaTodasAsTrocas()
    {
        _plc.Montar(Clp, Tabela);
        _plc.DefinirRitmo(Clp, 15000, 3600);
        _plc.DefinirAutomatico(Clp, 15000, new AutomaticoSimulado(4, 1, 2));

        _tempo.Advance(TimeSpan.FromHours(1));
        var contador = (await Ler()).ContadorProducao!.Value;

        // Se a hora inteira contasse como rodando seriam 3600; houve paradas no meio.
        Assert.InRange(contador, 1700, 3500);
        Assert.True(Db0().ProximaTrocaUtc > _tempo.GetUtcNow().UtcDateTime);
    }

    [Fact]
    public void Automatico_Desligado_OTempoNaoConta_NemAsTrocas()
    {
        _plc.Montar(Clp, Tabela);
        _plc.DefinirAutomatico(Clp, 15000, new AutomaticoSimulado(4, 1, 2));
        var faltava = Db0().ProximaTrocaUtc!.Value - _tempo.GetUtcNow().UtcDateTime;

        _plc.DefinirLigado(Clp, false);
        _tempo.Advance(TimeSpan.FromHours(3));
        _plc.DefinirLigado(Clp, true);

        var db = Db0();
        Assert.Equal("Operando", db.Situacao);
        Assert.Equal(faltava, db.ProximaTrocaUtc!.Value - _tempo.GetUtcNow().UtcDateTime);
    }

    [Fact]
    public void Automatico_EscolherASituacaoAMao_ValeAteAProximaTroca()
    {
        _plc.Montar(Clp, Tabela);
        _plc.DefinirAutomatico(Clp, 15000, new AutomaticoSimulado(4, 1, 2));

        _plc.DefinirSituacao(Clp, 15000, "Porta aberta");
        Assert.Equal("Porta aberta", Db0().Situacao);

        _tempo.Advance(TimeSpan.FromMinutes(2).Add(TimeSpan.FromSeconds(1))); // a parada dura no máximo 2 min
        Assert.Equal("Operando", Db0().Situacao);
    }

    [Fact]
    public void Automatico_Desligar_DeixaASituacaoComoEsta()
    {
        _plc.Montar(Clp, Tabela);
        _plc.DefinirAutomatico(Clp, 15000, new AutomaticoSimulado(4, 1, 2));

        _plc.DefinirAutomatico(Clp, 15000, null);
        _tempo.Advance(TimeSpan.FromHours(1));

        var db = Db0();
        Assert.Equal("Operando", db.Situacao);
        Assert.Null(db.Automatico);
        Assert.Null(db.ProximaTrocaUtc);
    }

    [Theory]
    [InlineData(0d, 1d, 2d)]
    [InlineData(4d, 0d, 2d)]
    [InlineData(4d, 3d, 2d)]
    public void Automatico_ComTemposInvalidos_ERecusado(double rodando, double minima, double maxima)
    {
        _plc.Montar(Clp, Tabela);

        Assert.Throws<ArgumentException>(() => _plc.DefinirAutomatico(Clp, 15000, new AutomaticoSimulado(rodando, minima, maxima)));
    }

    /// <summary>A tabela padrão inteira, do jeito que o Desenvolvedor vai usar.</summary>
    [Fact]
    public async Task TabelaPadrao_SimulaCadaEstadoDoBloco()
    {
        var padrao = TabelaPlcPadrao.SanmartinWeihenstephan();
        _plc.Montar(Clp, padrao);

        foreach (var linha in padrao.Linhas.Where(l => l.EhSituacao))
        {
            _plc.DefinirSituacao(Clp, 15000, linha.Texto);
            Assert.Equal(linha.Texto, (await Ler(padrao)).Situacao!.Texto);
        }
    }
}
