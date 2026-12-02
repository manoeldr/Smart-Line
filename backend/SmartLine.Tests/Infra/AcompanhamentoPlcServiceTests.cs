using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using SmartLine.Core.Coleta;
using SmartLine.Core.Entities.Global;
using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Enums;
using SmartLine.Core.Interfaces;
using SmartLine.Core.Plc;
using SmartLine.Infrastructure.Data;
using SmartLine.Infrastructure.Repositories;

namespace SmartLine.Tests.Infra;

/// <summary>
/// Iniciar, carregar e finalizar a medição automática (pelo PLC) de uma Paletizadora.
/// Banco em memória com o esquema real; nenhum PLC envolvido — só o que é gravado.
/// </summary>
public class AcompanhamentoPlcServiceTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private readonly BancoEmMemoria _banco = new();
    private readonly FakeTimeProvider _tempo = new(T0);
    private readonly Guid _usuario = Guid.NewGuid();
    private readonly Guid _maquinaCatalogo = Guid.NewGuid();
    private readonly Guid _maquinaLinha = Guid.NewGuid();
    private readonly Guid _tabela;

    public AcompanhamentoPlcServiceTests()
    {
        using var db = _banco.NovoContexto();
        var cliente = new Cliente { Id = Guid.NewGuid(), Nome = "Cliente" };
        var linha = new Linha { Id = Guid.NewGuid(), ClienteId = cliente.Id, Nome = "Linha 1" };
        db.AddRange(
            cliente, linha,
            new Maquina { Id = _maquinaCatalogo, Nome = "Paletizadora", Ativo = true },
            new Usuario { Id = _usuario, Nome = "Auditor", Login = "auditor", SenhaHash = "x", Nivel = NivelUsuario.Auditor },
            new MaquinaLinha { Id = _maquinaLinha, LinhaId = linha.Id, MaquinaId = _maquinaCatalogo, VelocidadeNominal = 24000, Ativo = true });
        db.SaveChanges();

        _tabela = new TabelasPlcService(db).SalvarAsync(PedidoTabela("Paletizadora Sanmartin")).GetAwaiter().GetResult()!.Id;
    }

    public void Dispose() => _banco.Dispose();

    private static SalvarTabelaPlcRequest PedidoTabela(string nome, bool comContador = true, Guid? id = null) => new(
        id,
        nome,
        LeituraStatusPlc.PorBit,
        comContador
            ? new[] { new DadoTabelaPlcDto(DadoPlc.Status, TipoDadoPlc.UDInt, 8, null), new DadoTabelaPlcDto(DadoPlc.ContadorProducao, TipoDadoPlc.UDInt, 52, null) }
            : new[] { new DadoTabelaPlcDto(DadoPlc.Status, TipoDadoPlc.UDInt, 8, null) },
        [
            new StatusTabelaPlcDto(1024, "Falha do equipamento", ContaComoPlc.ParadaInterna),
            new StatusTabelaPlcDto(8, "Falta de produto", ContaComoPlc.ParadaExterna),
            new StatusTabelaPlcDto(1, "Limpeza", ContaComoPlc.ParadaProgramada),
            new StatusTabelaPlcDto(128, "Operando", ContaComoPlc.Rodando)
        ]);

    private IniciarAcompanhamentoPlcRequest Pedido() =>
        new(_maquinaLinha, _tabela, "192.168.10.50", 15000, Multiplicador: 1200, ProducaoInicial: 500, Computador: "PC-LINHA");

    private AcompanhamentoPlcService Servico(SmartLineDbContext db) => new(db, _tempo, new OpcoesColetaIot());

    private async Task<ResultadoIniciarAcompanhamento> Iniciar(IniciarAcompanhamentoPlcRequest? pedido = null)
    {
        await using var db = _banco.NovoContexto();
        return await Servico(db).IniciarAsync(_usuario, pedido ?? Pedido());
    }

    private async Task<string> Recusa(IniciarAcompanhamentoPlcRequest pedido)
    {
        var r = await Iniciar(pedido);
        Assert.Null(r.Iniciado);
        return r.Erro!;
    }

    // ---------------------------------------------------------------
    // Iniciar
    // ---------------------------------------------------------------

    [Fact]
    public async Task Inicia_GravandoAcompanhamentoAutomatico_ESessaoDoDia()
    {
        var r = await Iniciar();

        Assert.Null(r.Erro);
        await using var db = _banco.NovoContexto();

        var a = db.Acompanhamentos.Single();
        Assert.Equal(r.Iniciado!.AcompanhamentoId, a.Id);
        Assert.Equal(TipoColeta.Automatico, a.TipoColeta);
        Assert.Equal((_maquinaLinha, _usuario, T0.UtcDateTime), (a.MaquinaLinhaId, a.UsuarioId, a.IniciadoEm));
        Assert.Equal(10, a.TempoDeteccaoParadaSegundos); // Z padrão do Automático
        Assert.Null(a.EnderecoIpWise);
        Assert.NotNull(a.ConfiguracaoPlc);

        var s = db.Sessoes.Include(x => x.Producoes).Single();
        Assert.Equal(r.Iniciado.SessaoId, s.Id);
        Assert.Equal((TipoColeta.Automatico, StatusSessao.EmAndamento, a.Id), (s.TipoColeta, s.Status, s.AcompanhamentoId!.Value));
        Assert.Equal((24000m, "PC-LINHA", T0.UtcDateTime), (s.VelocidadeNominal, s.IniciadaNoComputador, s.Inicio));
        Assert.Equal(500, Assert.Single(s.Producoes).Quantidade); // produção até então
    }

    [Fact]
    public async Task Inicia_CriandoNaMaquinaOsMotivosDaTabela()
    {
        await Iniciar();

        await using var db = _banco.NovoContexto();
        var motivos = db.MotivosParada.OrderBy(m => m.Nome).ToList();

        Assert.Equal(new[] { "Falha do equipamento", "Falta de produto", "Limpeza" }, motivos.Select(m => m.Nome));
        Assert.Equal(new[] { TipoParada.Interna, TipoParada.Externa, TipoParada.Planejada }, motivos.Select(m => m.Tipo));

        // Interno e externo são da máquina; o programado é da instalação inteira.
        Assert.Equal(new Guid?[] { _maquinaCatalogo, _maquinaCatalogo, null }, motivos.Select(m => m.MaquinaId));
    }

    [Fact]
    public async Task Inicia_ReaproveitandoMotivoQueJaExiste_SemDiferenciarMaiusculas()
    {
        Guid existente;
        await using (var db = _banco.NovoContexto())
        {
            var motivo = new MotivoParada { Id = Guid.NewGuid(), MaquinaId = _maquinaCatalogo, Nome = "FALTA DE PRODUTO", Tipo = TipoParada.Externa };
            db.Add(motivo);
            await db.SaveChangesAsync();
            existente = motivo.Id;
        }

        var r = await Iniciar();

        await using var verificacao = _banco.NovoContexto();
        Assert.Equal(3, await verificacao.MotivosParada.CountAsync());
        var carregada = await Servico(verificacao).CarregarAsync(r.Iniciado!.AcompanhamentoId);
        Assert.Equal(existente, carregada.Configuracao.MotivosPorStatus[8]);
    }

    [Fact]
    public async Task SegundaMedicaoNaMesmaMaquina_NaoDuplicaMotivos()
    {
        var primeira = await Iniciar();
        await Finalizar(primeira.Iniciado!.AcompanhamentoId);

        Assert.Null((await Iniciar()).Erro);

        await using var db = _banco.NovoContexto();
        Assert.Equal(3, await db.MotivosParada.CountAsync());
    }

    [Fact]
    public async Task ComSimulador_NaoPrecisaDeIp()
    {
        var r = await Iniciar(Pedido() with { Ip = null, Simulado = true });

        Assert.Null(r.Erro);
        await using var db = _banco.NovoContexto();
        Assert.True((await Servico(db).CarregarAsync(r.Iniciado!.AcompanhamentoId)).Conexao.Simulado);
    }

    // ---------------------------------------------------------------
    // Recusas
    // ---------------------------------------------------------------

    [Fact]
    public async Task TabelaComStatusEmBranco_ERecusada_DizendoQuais()
    {
        Guid padrao;
        await using (var db = _banco.NovoContexto())
        {
            var servico = new TabelasPlcService(db);
            padrao = (await servico.SalvarAsync(new SalvarTabelaPlcRequest(
                null, "Em branco", LeituraStatusPlc.PorBit,
                [new DadoTabelaPlcDto(DadoPlc.Status, TipoDadoPlc.UDInt, 8, null), new DadoTabelaPlcDto(DadoPlc.ContadorProducao, TipoDadoPlc.UDInt, 52, null)],
                [new StatusTabelaPlcDto(128, "Operando", ContaComoPlc.Rodando), new StatusTabelaPlcDto(1, "Parada", null)])))!.Id;
        }

        var erro = await Recusa(Pedido() with { TabelaPlcId = padrao });

        Assert.Contains("Parada", erro);
        Assert.Contains("conta como", erro);
        await using var verificacao = _banco.NovoContexto();
        Assert.Empty(verificacao.Acompanhamentos);
        Assert.Empty(verificacao.MotivosParada);
    }

    [Fact]
    public async Task TabelaQueNaoExiste_ERecusada()
    {
        Assert.Contains("tabela de PLC", await Recusa(Pedido() with { TabelaPlcId = Guid.NewGuid() }));
    }

    [Fact]
    public async Task MaquinaQueMedeProducao_ComTabelaSemContador_ERecusada()
    {
        Guid semContador;
        await using (var db = _banco.NovoContexto())
            semContador = (await new TabelasPlcService(db).SalvarAsync(PedidoTabela("Só status", comContador: false)))!.Id;

        Assert.Contains("contador de produção", await Recusa(Pedido() with { TabelaPlcId = semContador }));
    }

    [Fact]
    public async Task MaquinaJaEmMedicao_ERecusada()
    {
        await Iniciar();

        Assert.Equal("Já existe uma medição em andamento nesta máquina.", await Recusa(Pedido()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("192.168.10")]
    [InlineData("plc-da-linha")]
    public async Task IpAusenteOuInvalido_ERecusado(string? ip)
    {
        Assert.Contains("IP do PLC", await Recusa(Pedido() with { Ip = ip }));
    }

    [Fact]
    public async Task NumerosInvalidos_SaoRecusados()
    {
        Assert.Contains("DB", await Recusa(Pedido() with { NumeroDb = 0 }));
        Assert.Contains("multiplicador", await Recusa(Pedido() with { Multiplicador = 0 }));
        Assert.Contains("Z", await Recusa(Pedido() with { TempoDeteccaoParadaSegundos = -1 }));
        Assert.Contains("CPU", await Recusa(Pedido() with { Cpu = "S7200" }));
        Assert.Contains("produção até então", await Recusa(Pedido() with { ProducaoInicial = -1 }));
    }

    [Fact]
    public async Task ZIgualAZero_EAceito()
    {
        var r = await Iniciar(Pedido() with { TempoDeteccaoParadaSegundos = 0 });

        await using var db = _banco.NovoContexto();
        Assert.Equal(TimeSpan.Zero, (await Servico(db).CarregarAsync(r.Iniciado!.AcompanhamentoId)).Configuracao.TempoDeteccaoParada);
    }

    // ---------------------------------------------------------------
    // Carregar
    // ---------------------------------------------------------------

    [Fact]
    public async Task Carrega_OQueOColetorPrecisa()
    {
        var r = await Iniciar();

        await using var db = _banco.NovoContexto();
        var c = await Servico(db).CarregarAsync(r.Iniciado!.AcompanhamentoId);

        Assert.Equal((_maquinaLinha, T0.UtcDateTime), (c.MaquinaLinhaId, c.IniciadoEmUtc));
        Assert.Equal(new ConexaoPlc("192.168.10.50", 15000), c.Conexao);
        Assert.Equal(1200, c.Configuracao.Multiplicador);
        Assert.Equal(TimeSpan.FromSeconds(10), c.Configuracao.TempoDeteccaoParada);
        Assert.Equal(TimeSpan.FromSeconds(90), c.Configuracao.TempoSemComunicacao);
        Assert.Equal(52, c.Configuracao.Tabela.Ponto(DadoPlc.ContadorProducao)!.Byte);
        Assert.Equal(3, c.Configuracao.MotivosPorStatus.Count);
        Assert.Null(c.ContadorProducao);
    }

    [Fact]
    public async Task EditarOuExcluirATabela_NaoMudaAMedicaoEmAndamento()
    {
        var r = await Iniciar();

        await using (var db = _banco.NovoContexto())
        {
            var tabelas = new TabelasPlcService(db);
            await tabelas.SalvarAsync(PedidoTabela("Outro nome", comContador: false, id: _tabela));
            await tabelas.ExcluirAsync(_tabela);
        }

        await using var verificacao = _banco.NovoContexto();
        var c = await Servico(verificacao).CarregarAsync(r.Iniciado!.AcompanhamentoId);
        Assert.Equal("Paletizadora Sanmartin", c.Configuracao.Tabela.Nome);
        Assert.True(c.Configuracao.Tabela.Le(DadoPlc.ContadorProducao));
    }

    [Fact]
    public async Task Carregar_MedicaoQueNaoExiste_DaErro()
    {
        await using var db = _banco.NovoContexto();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Servico(db).CarregarAsync(Guid.NewGuid()));
    }

    // ---------------------------------------------------------------
    // Em andamento, finalizar e última configuração
    // ---------------------------------------------------------------

    /// <summary>O finalizar é o mesmo do Semi Automático, chamado como está.</summary>
    private async Task<ResultadoFinalizacao> Finalizar(Guid acompanhamentoId)
    {
        _tempo.Advance(TimeSpan.FromHours(1));
        await using var db = _banco.NovoContexto();
        return await new AcompanhamentoService(db, new RegrasPadraoService(db), _tempo, new OpcoesColetaIot())
            .FinalizarAsync(acompanhamentoId, _usuario, podeFinalizarDeOutros: false);
    }

    [Fact]
    public async Task Finalizar_FechaASessao_ELiberaAMaquina()
    {
        var r = await Iniciar();
        await using (var db = _banco.NovoContexto())
            Assert.Equal(r.Iniciado!.AcompanhamentoId, Assert.Single(await Servico(db).ListarEmAndamentoAsync()));

        Assert.Equal(ResultadoFinalizacao.Finalizado, await Finalizar(r.Iniciado!.AcompanhamentoId));

        await using var verificacao = _banco.NovoContexto();
        Assert.Empty(await Servico(verificacao).ListarEmAndamentoAsync());
        var sessao = verificacao.Sessoes.Single();
        Assert.Equal((StatusSessao.Finalizada, T0.UtcDateTime.AddHours(1)), (sessao.Status, sessao.Fim!.Value));
        Assert.Null((await Iniciar()).Erro); // máquina livre de novo
    }

    [Fact]
    public async Task UltimaConfiguracao_TrazComoFoiAUltimaMedicao()
    {
        await using (var db = _banco.NovoContexto())
            Assert.Null(await Servico(db).UltimaConfiguracaoAsync(_maquinaLinha));

        var r = await Iniciar(Pedido() with { TempoDeteccaoParadaSegundos = 25, Rack = 1, Slot = 2 });
        await Finalizar(r.Iniciado!.AcompanhamentoId);

        await using var verificacao = _banco.NovoContexto();
        var u = await Servico(verificacao).UltimaConfiguracaoAsync(_maquinaLinha);

        Assert.NotNull(u);
        Assert.Equal(("Paletizadora Sanmartin", _tabela, 1200, 25), (u.NomeTabela, u.TabelaPlcId!.Value, u.Multiplicador, u.TempoDeteccaoParadaSegundos));
        Assert.Equal(new ConexaoPlc("192.168.10.50", 15000, 1, 2), u.Conexao);
    }
}
