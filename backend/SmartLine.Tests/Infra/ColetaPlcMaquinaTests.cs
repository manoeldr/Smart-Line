using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using SmartLine.Core.Coleta;
using SmartLine.Core.Entities.Global;
using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Enums;
using SmartLine.Core.Interfaces;
using SmartLine.Core.Plc;
using SmartLine.Infrastructure.Coleta;
using SmartLine.Infrastructure.Repositories;
using SmartLine.Plc.Coleta;
using SmartLine.Plc.Simulacao;

namespace SmartLine.Tests.Infra;

/// <summary>
/// A coleta de uma medição automática, ciclo a ciclo, com o que fica gravado no banco.
/// Paletizadora a 1200 garrafas por palete, produção até então de 500, Z de 10 s. O PLC é um
/// roteiro (<see cref="FonteRoteiro"/>) e o relógio é de mentira: cada teste avança o tempo e
/// diz o que o PLC responde.
/// </summary>
public class ColetaPlcMaquinaTests : IDisposable
{
    private const long Operando = 128;
    private const long Falta = 8;

    private static readonly DateTimeOffset T0 = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private readonly BancoEmMemoria _banco = new();
    private readonly FakeTimeProvider _tempo = new(T0);
    private readonly FonteRoteiro _plc = new();
    private readonly Guid _usuario = Guid.NewGuid();
    private readonly Guid _maquinaLinha = Guid.NewGuid();
    private readonly Guid _tabela;
    private bool _bancoForaDoAr;

    public ColetaPlcMaquinaTests()
    {
        using var db = _banco.NovoContexto();
        var cliente = new Cliente { Id = Guid.NewGuid(), Nome = "Cliente" };
        var linha = new Linha { Id = Guid.NewGuid(), ClienteId = cliente.Id, Nome = "Linha 1" };
        var maquina = new Maquina { Id = Guid.NewGuid(), Nome = "Paletizadora", Ativo = true };
        db.AddRange(
            cliente, linha, maquina,
            new Usuario { Id = _usuario, Nome = "Auditor", Login = "auditor", SenhaHash = "x", Nivel = NivelUsuario.Auditor },
            new MaquinaLinha { Id = _maquinaLinha, LinhaId = linha.Id, MaquinaId = maquina.Id, VelocidadeNominal = 24000, Ativo = true });
        db.SaveChanges();

        _tabela = new TabelasPlcService(db).SalvarAsync(new SalvarTabelaPlcRequest(
            null, "Paletizadora", 15000,
            [
                new LinhaTabelaPlcDto("Falta de produto", true, TipoDadoPlc.Bool, 11, 3, UsoPlc.ParadaExterna),
                new LinhaTabelaPlcDto("Operando", true, TipoDadoPlc.Bool, 11, 7, UsoPlc.Rodando),
                new LinhaTabelaPlcDto("Total de paletes", true, TipoDadoPlc.UDInt, 52, null, UsoPlc.Producao)
            ])).GetAwaiter().GetResult()!.Id;
    }

    public void Dispose() => _banco.Dispose();

    private DateTime Em(int segundos) => T0.UtcDateTime.AddSeconds(segundos);

    /// <summary>Cada gravação num contexto novo, como no backend (um escopo por operação).</summary>
    private async Task ComGravador(Func<IGravadorColetaPlc, Task> acao)
    {
        if (_bancoForaDoAr)
            throw new InvalidOperationException("banco fora do ar");

        await using var db = _banco.NovoContexto();
        await acao(new GravadorColetaPlc(db, new RegistradorColeta(db)));
    }

    private async Task<ColetaPlcMaquina> Iniciar()
    {
        await using var db = _banco.NovoContexto();
        var servico = new AcompanhamentoPlcService(db, _tempo, new OpcoesColetaIot());
        var r = await servico.IniciarAsync(_usuario, new IniciarAcompanhamentoPlcRequest(
            _maquinaLinha, _tabela, "192.168.10.50", 15000, Multiplicador: 1200, ProducaoInicial: 500));
        Assert.Null(r.Erro);

        var c = await servico.CarregarAsync(r.Iniciado!.AcompanhamentoId);
        var estado = new EstadoMaquinaPlc(c.Configuracao, c.ContadorProducao, c.ContadorRefugo, null, c.IniciadoEmUtc);
        return new ColetaPlcMaquina(c.AcompanhamentoId, c.MaquinaLinhaId, _plc, estado, ComGravador, _tempo, new OpcoesColetaIot(), c.IniciadoEmUtc);
    }

    /// <summary>Passam-se os segundos e o PLC responde.</summary>
    /// <summary>O sinal de situação que estaria ligado no PLC; os números são só o apelido de cada um nos testes.</summary>
    private static LinhaPlc Sinal(long status) => status == Operando
        ? new LinhaPlc("Operando", true, TipoDadoPlc.Bool, 11, 7, UsoPlc.Rodando)
        : new LinhaPlc("Falta de produto", true, TipoDadoPlc.Bool, 11, 3, UsoPlc.ParadaExterna);

    private async Task Leitura(ColetaPlcMaquina coleta, int depoisDeSegundos, long status, long contador)
    {
        _tempo.Advance(TimeSpan.FromSeconds(depoisDeSegundos));
        _plc.Responde(new AmostraPlc { TimestampUtc = _tempo.GetUtcNow().UtcDateTime, Situacao = Sinal(status), ContadorProducao = contador });
        Assert.True(await coleta.CicloAsync());
    }

    /// <summary>Passam-se os segundos e o PLC não responde.</summary>
    private async Task SemResposta(ColetaPlcMaquina coleta, int depoisDeSegundos)
    {
        _tempo.Advance(TimeSpan.FromSeconds(depoisDeSegundos));
        _plc.Falha();
        Assert.False(await coleta.CicloAsync());
    }

    private List<Producao> Leituras(Guid? sessaoId = null)
    {
        using var db = _banco.NovoContexto();
        return db.Producoes.Where(p => sessaoId == null || p.SessaoId == sessaoId).OrderBy(p => p.Hora).ToList();
    }

    // ---------------------------------------------------------------
    // Paradas
    // ---------------------------------------------------------------

    [Fact]
    public async Task FaltaDeProdutoPorMaisQueZ_GravaAParada_ComOMotivoDaTabela()
    {
        await using var coleta = await Iniciar();
        await Leitura(coleta, 1, Operando, 100);
        await Leitura(coleta, 1, Falta, 100);    // 12:00:02 — o status mudou
        await Leitura(coleta, 5, Falta, 100);    // ainda dentro do Z

        await using (var db = _banco.NovoContexto())
            Assert.Empty(db.Paradas);

        await Leitura(coleta, 5, Falta, 100);    // 12:00:12 — 10 s parada: confirma

        await using (var db = _banco.NovoContexto())
        {
            var parada = db.Paradas.Include(p => p.Motivo).Single();
            Assert.Equal(Em(2), parada.Inicio);  // início no instante da mudança, não na confirmação
            Assert.Null(parada.Fim);
            Assert.Equal(("Falta de produto", TipoParada.Externa), (parada.Motivo!.Nome, parada.Motivo.Tipo));
        }

        await Leitura(coleta, 30, Operando, 100); // 12:00:42 — voltou

        await using var verificacao = _banco.NovoContexto();
        Assert.Equal(Em(42), verificacao.Paradas.Single().Fim);
    }

    // ---------------------------------------------------------------
    // Produção
    // ---------------------------------------------------------------

    [Fact]
    public async Task Producao_FicaEmMemoria_EVaiParaOBancoACada5Minutos_ComAPosicaoDoContador()
    {
        await using var coleta = await Iniciar();
        await Leitura(coleta, 1, Operando, 100);   // referência
        await Leitura(coleta, 60, Operando, 101);
        await Leitura(coleta, 60, Operando, 102);
        await Leitura(coleta, 60, Operando, 103);
        await Leitura(coleta, 60, Operando, 104);  // 12:04:01

        Assert.Equal(4800, coleta.Pendente.Garrafas);         // 4 paletes × 1200, ainda em memória
        Assert.Equal(500, Assert.Single(Leituras()).Quantidade); // só a produção até então
        await using (var db = _banco.NovoContexto())
        {
            var a = db.Acompanhamentos.Single();
            Assert.Equal(100, a.UltimoContadorProducaoPlc);     // de onde o contador partiu (guardado na 1ª leitura); depois, só junto com a produção
            Assert.Equal(Em(241), a.UltimaMensagemWiseEm);      // o instante da última leitura, sim (1 vez por minuto)
        }

        await Leitura(coleta, 60, Operando, 105);  // 12:05:01 — passou do múltiplo de 5 min

        Assert.True(coleta.Pendente.Vazia);
        Assert.Equal(new[] { 500, 6500 }, Leituras().Select(p => p.Quantidade)); // 500 + 5 × 1200
        await using var verificacao = _banco.NovoContexto();
        var acompanhamento = verificacao.Acompanhamentos.Single();
        Assert.Equal(105, acompanhamento.UltimoContadorProducaoPlc);
        Assert.Equal(Em(301), acompanhamento.UltimaMensagemWiseEm);
    }

    [Fact]
    public async Task FecharContas_GravaOPendenteNaHora()
    {
        await using var coleta = await Iniciar();
        await Leitura(coleta, 1, Operando, 100);
        await Leitura(coleta, 10, Operando, 103);

        await coleta.FecharContasAsync();

        Assert.True(coleta.Pendente.Vazia);
        Assert.Equal(new[] { 500, 4100 }, Leituras().Select(p => p.Quantidade));
        await using var db = _banco.NovoContexto();
        Assert.Equal(103, db.Acompanhamentos.Single().UltimoContadorProducaoPlc);
    }

    [Fact]
    public async Task GravacaoQueFalha_NaoPerdeAProducao_ElaVaiNaProximaVez()
    {
        await using var coleta = await Iniciar();
        await Leitura(coleta, 1, Operando, 100);
        await Leitura(coleta, 10, Operando, 102);

        _bancoForaDoAr = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => coleta.FecharContasAsync());
        Assert.Equal(2400, coleta.Pendente.Garrafas);

        _bancoForaDoAr = false;
        await coleta.FecharContasAsync();
        Assert.Equal(new[] { 500, 2900 }, Leituras().Select(p => p.Quantidade));
    }

    // ---------------------------------------------------------------
    // Comunicação
    // ---------------------------------------------------------------

    [Fact]
    public async Task PlcSemResponderPor90s_AbreOPeriodoSemComunicacao_ENaVoltaCreditaAProducao()
    {
        await using var coleta = await Iniciar();
        await Leitura(coleta, 1, Operando, 100);    // 12:00:01
        await SemResposta(coleta, 30);
        await SemResposta(coleta, 30);

        await using (var db = _banco.NovoContexto())
            Assert.Empty(db.PeriodosSemComunicacao);  // 60 s: ainda não

        await SemResposta(coleta, 30);                // 12:01:31 — 90 s sem leitura

        Assert.Equal(3, coleta.FalhasSeguidas);
        Assert.NotNull(coleta.UltimoErro);
        await using (var db = _banco.NovoContexto())
        {
            var periodo = db.PeriodosSemComunicacao.Single();
            Assert.Equal((_maquinaLinha, Em(1)), (periodo.MaquinaLinhaId, periodo.Inicio)); // desde a última leitura boa
            Assert.Null(periodo.Fim);
        }

        await Leitura(coleta, 60, Operando, 110);     // 12:02:31 — voltou, 10 paletes depois

        Assert.Equal(0, coleta.FalhasSeguidas);
        Assert.Null(coleta.UltimoErro);
        await using var verificacao = _banco.NovoContexto();
        Assert.Equal(Em(151), verificacao.PeriodosSemComunicacao.Single().Fim);

        // Produzido com o PLC fora do alcance: gravado já, numa leitura marcada (fora do OEE).
        var doPeriodo = Leituras().Last();
        Assert.Equal((12500, true), (doPeriodo.Quantidade, doPeriodo.SemComunicacao));
        Assert.True(coleta.Pendente.Vazia);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 4)]
    [InlineData(4, 8)]
    [InlineData(5, 16)]
    [InlineData(6, 30)]
    [InlineData(500, 30)]
    public void ComOPlcForaDoAr_AsTentativasVaoEspacando_Ate30s(int falhasSeguidas, int segundos)
    {
        Assert.Equal(TimeSpan.FromSeconds(segundos), ColetaPlcMaquina.Espera(falhasSeguidas));
    }

    // ---------------------------------------------------------------
    // Virada do dia e finalização
    // ---------------------------------------------------------------

    [Fact]
    public async Task MeiaNoite_FechaASessaoDoDia_EAbreADoNovoDia_ComoAutomatico()
    {
        // 23:59 em Brasília (02:59 UTC do dia seguinte).
        _tempo.SetUtcNow(new DateTimeOffset(2026, 12, 3, 2, 59, 0, TimeSpan.Zero));
        var meiaNoite = new DateTime(2026, 12, 3, 3, 0, 0, DateTimeKind.Utc);

        await using var coleta = await Iniciar();
        await Leitura(coleta, 1, Operando, 100);   // 23:59:01
        await Leitura(coleta, 30, Operando, 101);  // 23:59:31 — 1 palete no dia que termina
        await Leitura(coleta, 30, Operando, 102);  // 00:00:01 — 1 palete já no novo dia

        await using var db = _banco.NovoContexto();
        var sessoes = db.Sessoes.OrderBy(s => s.Inicio).ToList();
        Assert.Equal(2, sessoes.Count);

        var ontem = sessoes[0];
        Assert.Equal(StatusSessao.Finalizada, ontem.Status);
        Assert.Equal(MotivoFechamentoSessao.ViradaDoDia, ontem.MotivoFechamento);
        Assert.Equal(meiaNoite, ontem.Fim);
        Assert.Equal(new[] { 500, 1700 }, Leituras(ontem.Id).Select(p => p.Quantidade));

        var hoje = sessoes[1];
        Assert.Equal((StatusSessao.EmAndamento, TipoColeta.Automatico, meiaNoite), (hoje.Status, hoje.TipoColeta, hoje.Inicio));
        Assert.Equal(ontem.AcompanhamentoId, hoje.AcompanhamentoId);

        // O novo dia começa de onde o anterior parou, e já tem o palete de depois da meia-noite.
        Assert.Equal(new[] { 1700, 2900 }, Leituras(hoje.Id).Select(p => p.Quantidade));
    }

    [Fact]
    public async Task DepoisDeFinalizada_UmCicloAtrasadoNaoGravaNada()
    {
        await using var coleta = await Iniciar();
        await Leitura(coleta, 1, Operando, 100);
        await Leitura(coleta, 10, Operando, 101);
        await coleta.FecharContasAsync();

        await using (var db = _banco.NovoContexto())
        {
            var finalizar = new AcompanhamentoService(db, new RegrasPadraoService(db), _tempo, new OpcoesColetaIot());
            Assert.Equal(ResultadoFinalizacao.Finalizado,
                await finalizar.FinalizarAsync(coleta.AcompanhamentoId, _usuario, podeFinalizarDeOutros: false));
        }

        // O laço ainda deu uma volta antes de saber da finalização: parada longa e mais produção.
        await Leitura(coleta, 1, Falta, 105);
        await Leitura(coleta, 60, Falta, 105);
        await coleta.FecharContasAsync();

        await using var verificacao = _banco.NovoContexto();
        Assert.Empty(verificacao.Paradas);
        Assert.Equal(1700, Leituras().Max(p => p.Quantidade)); // os 4 paletes de depois não entraram
        Assert.Equal(101, verificacao.Acompanhamentos.Single().UltimoContadorProducaoPlc);
    }
}
