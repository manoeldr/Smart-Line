using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using SmartLine.Core.Coleta;
using SmartLine.Core.Entities.Global;
using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Enums;
using SmartLine.Core.Interfaces;
using SmartLine.Core.Iot;
using SmartLine.Core.Plc;
using SmartLine.Infrastructure.Coleta;
using SmartLine.Infrastructure.Repositories;
using SmartLine.Plc.Coleta;
using SmartLine.Plc.Simulacao;

namespace SmartLine.Tests.Infra;

/// <summary>
/// O coletor do Modo Automático: reconhecer medição iniciada, finalizar, largar a que foi
/// finalizada por fora e retomar depois de um reinício do backend.
/// O laço automático fica desligado: cada teste avança o relógio e pede o ciclo, com o PLC
/// respondendo o que o roteiro mandar. "Reiniciar o backend" é criar outro serviço sobre o
/// mesmo banco.
/// </summary>
public class ColetaPlcServiceTests : IDisposable
{
    private const long Operando = 128;
    private const long Falta = 8;

    private static readonly DateTimeOffset T0 = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private readonly BancoEmMemoria _banco = new();
    private readonly FakeTimeProvider _tempo = new(T0);
    private readonly FabricaDeRoteiros _plc = new();
    private readonly ServiceProvider _servicos;
    private readonly Guid _usuario = Guid.NewGuid();
    private readonly Guid _maquinaLinha = Guid.NewGuid();
    private readonly Guid _tabela;

    public ColetaPlcServiceTests()
    {
        using (var db = _banco.NovoContexto())
        {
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

        // Os mesmos serviços que o backend registra, sobre o banco em memória.
        var servicos = new ServiceCollection();
        servicos.AddScoped(_ => _banco.NovoContexto());
        servicos.AddSingleton<TimeProvider>(_tempo);
        servicos.AddSingleton(new OpcoesColetaIot());
        servicos.AddScoped<IRegrasPadraoService, RegrasPadraoService>();
        servicos.AddScoped<IAcompanhamentoService, AcompanhamentoService>();
        servicos.AddScoped<IAcompanhamentoPlcService, AcompanhamentoPlcService>();
        servicos.AddScoped<IRegistradorColeta, RegistradorColeta>();
        servicos.AddScoped<IGravadorColetaPlc, GravadorColetaPlc>();
        servicos.AddScoped<IRetomadaColetaPlcService, RetomadaColetaPlcService>();
        _servicos = servicos.BuildServiceProvider();
    }

    public void Dispose()
    {
        _servicos.Dispose();
        _banco.Dispose();
    }

    /// <summary>Um PLC de roteiro por medição ligada; <see cref="Atual"/> é o da última.</summary>
    private sealed class FabricaDeRoteiros : IFabricaFontePlc
    {
        public FonteRoteiro Atual { get; private set; } = new();
        public int Criadas { get; private set; }

        public IFontePlc Criar(ConexaoPlc conexao, TabelaPlc tabela)
        {
            Criadas++;
            Atual = new FonteRoteiro();
            return Atual;
        }
    }

    private DateTime Em(int segundos) => T0.UtcDateTime.AddSeconds(segundos);

    /// <summary>Um "backend": criar outro é como reiniciar.</summary>
    private ColetaPlcService NovoColetor() => new(
        _servicos.GetRequiredService<IServiceScopeFactory>(),
        _plc,
        _tempo,
        new OpcoesColetaIot(),
        new OpcoesColetaPlc { LacoAutomatico = false },
        NullLogger<ColetaPlcService>.Instance);

    private async Task<Guid> IniciarMedicao()
    {
        await using var escopo = _servicos.CreateAsyncScope();
        var r = await escopo.ServiceProvider.GetRequiredService<IAcompanhamentoPlcService>().IniciarAsync(
            _usuario,
            new IniciarAcompanhamentoPlcRequest(_maquinaLinha, _tabela, "192.168.10.50", 15000, Multiplicador: 1200, ProducaoInicial: 500));
        Assert.Null(r.Erro);
        return r.Iniciado!.AcompanhamentoId;
    }

    /// <summary>Passam-se os segundos, o PLC responde e o coletor faz um ciclo.</summary>
    /// <summary>O sinal de situação que estaria ligado no PLC; os números são só o apelido de cada um nos testes.</summary>
    private static LinhaPlc Sinal(long status) => status == Operando
        ? new LinhaPlc("Operando", true, TipoDadoPlc.Bool, 11, 7, UsoPlc.Rodando)
        : new LinhaPlc("Falta de produto", true, TipoDadoPlc.Bool, 11, 3, UsoPlc.ParadaExterna);

    private async Task Leitura(ColetaPlcService coletor, Guid medicao, int depoisDeSegundos, long status, long contador)
    {
        _tempo.Advance(TimeSpan.FromSeconds(depoisDeSegundos));
        _plc.Atual.Responde(new AmostraPlc { TimestampUtc = _tempo.GetUtcNow().UtcDateTime, Situacao = Sinal(status), ContadorProducao = contador });
        Assert.True(await coletor.CicloAsync(medicao));
    }

    private List<Producao> Leituras()
    {
        using var db = _banco.NovoContexto();
        return db.Producoes.OrderBy(p => p.Hora).ToList();
    }

    // ---------------------------------------------------------------
    // Reconhecer medições
    // ---------------------------------------------------------------

    [Fact]
    public async Task SemMedicaoAutomatica_OColetorSobeENaoFazNada()
    {
        var coletor = NovoColetor();

        await coletor.RetomarAsync();
        await coletor.SincronizarAsync();

        Assert.Empty(coletor.Situacoes());
        Assert.Equal(0, _plc.Criadas);
        Assert.False(await coletor.CicloAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task MedicaoIniciada_PassaASerColetada_NaConferenciaComOBanco()
    {
        var coletor = NovoColetor();
        var medicao = await IniciarMedicao();
        Assert.Empty(coletor.Situacoes());

        await coletor.SincronizarAsync();

        var antes = Assert.Single(coletor.Situacoes());
        Assert.Equal((medicao, _maquinaLinha, SituacaoMaquina.AguardandoPrimeiraAmostra), (antes.AcompanhamentoId, antes.MaquinaLinhaId, antes.Situacao));

        await Leitura(coletor, medicao, 1, Operando, 100);

        var depois = coletor.SituacaoDaMaquina(_maquinaLinha);
        Assert.NotNull(depois);
        Assert.Equal((SituacaoMaquina.Rodando, "Operando", 100L), (depois.Situacao, depois.TextoStatus, depois.ContadorProducao!.Value));
        Assert.Equal(Em(1), depois.UltimaLeituraUtc);
        Assert.Equal(0, depois.FalhasSeguidas);

        // Conferir de novo não liga a mesma medição duas vezes.
        await coletor.SincronizarAsync();
        Assert.Equal(1, _plc.Criadas);
    }

    [Fact]
    public async Task PlcForaDoAr_ApareceNoRetrato()
    {
        var coletor = NovoColetor();
        var medicao = await IniciarMedicao();
        await coletor.SincronizarAsync();

        _tempo.Advance(TimeSpan.FromSeconds(1));
        _plc.Atual.Falha("cabo solto");
        await coletor.CicloAsync(medicao);

        var situacao = coletor.SituacaoDaMaquina(_maquinaLinha)!;
        Assert.Equal(1, situacao.FalhasSeguidas);
        Assert.Contains("cabo solto", situacao.UltimoErro);
    }

    // ---------------------------------------------------------------
    // Finalizar
    // ---------------------------------------------------------------

    [Fact]
    public async Task Finalizar_GravaOQueEstavaEmMemoria_FechaASessao_EParaDeColetar()
    {
        var coletor = NovoColetor();
        var medicao = await IniciarMedicao();
        await coletor.SincronizarAsync();
        var plc = _plc.Atual;
        await Leitura(coletor, medicao, 1, Operando, 100);
        await Leitura(coletor, medicao, 10, Operando, 103); // 3 paletes, ainda só em memória

        var resultado = await coletor.FinalizarAsync(medicao, _usuario, podeFinalizarDeOutros: false);

        Assert.Equal(ResultadoFinalizacao.Finalizado, resultado);
        Assert.Equal(4100, Leituras().Max(p => p.Quantidade)); // 500 + 3 × 1200
        await using var db = _banco.NovoContexto();
        Assert.Equal(StatusSessao.Finalizada, db.Sessoes.Single().Status);
        Assert.NotNull(db.Acompanhamentos.Single().FinalizadoEm);

        Assert.Empty(coletor.Situacoes());
        Assert.True(plc.Descartada);                        // conexão com o PLC fechada
        Assert.False(await coletor.CicloAsync(medicao));
    }

    [Fact]
    public async Task FinalizarSemPermissao_AColetaContinua()
    {
        var coletor = NovoColetor();
        var medicao = await IniciarMedicao();
        await coletor.SincronizarAsync();
        await Leitura(coletor, medicao, 1, Operando, 100);

        var resultado = await coletor.FinalizarAsync(medicao, usuarioId: Guid.NewGuid(), podeFinalizarDeOutros: false);

        Assert.Equal(ResultadoFinalizacao.SemPermissao, resultado);
        Assert.Single(coletor.Situacoes());
        await Leitura(coletor, medicao, 1, Operando, 101);   // segue lendo normalmente
    }

    [Fact]
    public async Task MedicaoFinalizadaPorFora_ELargadaNaConferencia()
    {
        var coletor = NovoColetor();
        var medicao = await IniciarMedicao();
        await coletor.SincronizarAsync();
        var plc = _plc.Atual;
        await Leitura(coletor, medicao, 1, Operando, 100);

        await using (var escopo = _servicos.CreateAsyncScope())
        {
            await escopo.ServiceProvider.GetRequiredService<IAcompanhamentoService>()
                .FinalizarAsync(medicao, _usuario, podeFinalizarDeOutros: false);
        }

        await coletor.SincronizarAsync();

        Assert.Empty(coletor.Situacoes());
        Assert.True(plc.Descartada);
    }

    // ---------------------------------------------------------------
    // Retomada depois de reinício
    // ---------------------------------------------------------------

    [Fact]
    public async Task BackendReiniciado_FechaAParadaNaUltimaLeitura_MarcaSemComunicacao_ECreditaAProducaoNaVolta()
    {
        var antesDaQueda = NovoColetor();
        var medicao = await IniciarMedicao();
        await antesDaQueda.SincronizarAsync();
        await Leitura(antesDaQueda, medicao, 1, Operando, 100);
        await Leitura(antesDaQueda, medicao, 1, Falta, 100);    // 12:00:02
        await Leitura(antesDaQueda, medicao, 10, Falta, 100);   // 12:00:12 — parada confirmada
        await Leitura(antesDaQueda, medicao, 28, Falta, 100);   // 12:00:40
        await Leitura(antesDaQueda, medicao, 30, Falta, 100);   // 12:01:10 — última leitura antes da queda

        // O backend cai sem aviso e volta 10 minutos depois.
        _tempo.Advance(TimeSpan.FromMinutes(10));
        var depoisDaQueda = NovoColetor();
        await depoisDaQueda.RetomarAsync();

        await using (var db = _banco.NovoContexto())
        {
            var parada = db.Paradas.Single();
            Assert.Equal((Em(2), Em(70)), (parada.Inicio, parada.Fim!.Value));   // fechada até onde se sabia
            var periodo = db.PeriodosSemComunicacao.Single();
            Assert.Equal(Em(70), periodo.Inicio);
            Assert.Null(periodo.Fim);
        }
        Assert.Equal(SituacaoMaquina.SemComunicacao, Assert.Single(depoisDaQueda.Situacoes()).Situacao);

        // O PLC responde de novo: a máquina voltou a rodar e fez 30 paletes no meio-tempo.
        await Leitura(depoisDaQueda, medicao, 5, Operando, 130);

        await using var verificacao = _banco.NovoContexto();
        Assert.Equal(Em(675), verificacao.PeriodosSemComunicacao.Single().Fim);
        var credito = Leituras().Last();
        Assert.Equal((36500, true), (credito.Quantidade, credito.SemComunicacao));   // 500 + 30 × 1200, fora do OEE
        Assert.Equal(SituacaoMaquina.Rodando, depoisDaQueda.SituacaoDaMaquina(_maquinaLinha)!.Situacao);
    }

    [Fact]
    public async Task BackendForaDoArNaViradaDoDia_ARetomadaFazAVirada()
    {
        _tempo.SetUtcNow(new DateTimeOffset(2026, 12, 3, 2, 58, 0, TimeSpan.Zero)); // 23:58 em Brasília
        var meiaNoite = new DateTime(2026, 12, 3, 3, 0, 0, DateTimeKind.Utc);

        var antesDaQueda = NovoColetor();
        var medicao = await IniciarMedicao();
        await antesDaQueda.SincronizarAsync();
        await Leitura(antesDaQueda, medicao, 1, Operando, 100);

        _tempo.Advance(TimeSpan.FromHours(2)); // volta às 01:58
        await NovoColetor().RetomarAsync();

        await using var db = _banco.NovoContexto();
        var sessoes = db.Sessoes.OrderBy(s => s.Inicio).ToList();
        Assert.Equal(2, sessoes.Count);
        Assert.Equal((StatusSessao.Finalizada, meiaNoite), (sessoes[0].Status, sessoes[0].Fim!.Value));
        Assert.Equal(MotivoFechamentoSessao.ViradaDoDia, sessoes[0].MotivoFechamento);
        Assert.Equal((StatusSessao.EmAndamento, TipoColeta.Automatico, meiaNoite), (sessoes[1].Status, sessoes[1].TipoColeta, sessoes[1].Inicio));
    }
}
