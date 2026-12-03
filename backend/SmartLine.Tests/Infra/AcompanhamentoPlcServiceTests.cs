using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using SmartLine.Core.Coleta;
using SmartLine.Core.Entities.Global;
using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Enums;
using SmartLine.Core.Interfaces;
using SmartLine.Core.Plc;
using SmartLine.Infrastructure.Coleta;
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

    private static readonly LinhaTabelaPlcDto[] Sinais =
    [
        new("Falha do equipamento", true, TipoDadoPlc.Bool, 10, 2, UsoPlc.ParadaInterna),
        new("Falta de produto", true, TipoDadoPlc.Bool, 11, 3, UsoPlc.ParadaExterna),
        new("Limpeza", true, TipoDadoPlc.Bool, 11, 0, UsoPlc.ParadaProgramada),
        new("Operando", true, TipoDadoPlc.Bool, 11, 7, UsoPlc.Rodando)
    ];

    private static readonly LinhaTabelaPlcDto Contador = new("Total de paletes", true, TipoDadoPlc.UDInt, 52, null, UsoPlc.Producao);

    // Campos extras: dois de escolher ao iniciar e um sempre coletado.
    private static readonly LinhaTabelaPlcDto[] Extras =
    [
        new("Consumo de água", false, TipoDadoPlc.Real, 60, null, UsoPlc.SoMostrar),
        new("Soda", false, TipoDadoPlc.Real, 64, null, UsoPlc.SoMostrar),
        new("Energia", true, TipoDadoPlc.Real, 68, null, UsoPlc.SoMostrar)
    ];

    private static SalvarTabelaPlcRequest PedidoTabela(string nome, bool comContador = true, Guid? id = null, bool comExtras = false)
    {
        var linhas = new List<LinhaTabelaPlcDto>(Sinais);
        if (comContador)
            linhas.Add(Contador);
        if (comExtras)
            linhas.AddRange(Extras);

        return new SalvarTabelaPlcRequest(id, nome, 15000, linhas);
    }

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
        Assert.Equal(existente, carregada.Configuracao.MotivosPorLinha["Falta de produto"]);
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
    public async Task TabelaComLinhaSemUsarComo_ERecusada_DizendoQuais()
    {
        Guid padrao;
        await using (var db = _banco.NovoContexto())
        {
            var servico = new TabelasPlcService(db);
            padrao = (await servico.SalvarAsync(new SalvarTabelaPlcRequest(
                null, "Em branco", 15000,
                [
                    new LinhaTabelaPlcDto("Operando", true, TipoDadoPlc.Bool, 11, 7, UsoPlc.Rodando),
                    new LinhaTabelaPlcDto("Parada", true, TipoDadoPlc.Bool, 11, 0, null),
                    Contador
                ])))!.Id;
        }

        var erro = await Recusa(Pedido() with { TabelaPlcId = padrao });

        Assert.Contains("Parada", erro);
        Assert.Contains("usar como", erro);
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

        Assert.Contains("Produção", await Recusa(Pedido() with { TabelaPlcId = semContador }));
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
        Assert.Equal(52, c.Configuracao.Tabela.Linha(UsoPlc.Producao)!.Byte);
        Assert.Equal(3, c.Configuracao.MotivosPorLinha.Count);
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
        Assert.True(c.Configuracao.Tabela.Le(UsoPlc.Producao));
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
        Assert.Empty(u.CamposOpcionais);
    }

    // ---------------------------------------------------------------
    // DB da tabela e campos opcionais
    // ---------------------------------------------------------------

    [Fact]
    public async Task SemInformarODb_ValeODaTabela_EComAjuste_ValeOInformado()
    {
        var r = await Iniciar(Pedido() with { NumeroDb = null });
        await using (var db = _banco.NovoContexto())
            Assert.Equal(15000, (await Servico(db).CarregarAsync(r.Iniciado!.AcompanhamentoId)).Conexao.NumeroDb);
        await Finalizar(r.Iniciado!.AcompanhamentoId);

        var ajustada = await Iniciar(Pedido() with { NumeroDb = 15010 });
        await using var verificacao = _banco.NovoContexto();
        var c = await Servico(verificacao).CarregarAsync(ajustada.Iniciado!.AcompanhamentoId);
        Assert.Equal(15010, c.Conexao.NumeroDb);
        Assert.Equal(15010, c.Configuracao.Tabela.NumeroDb);
    }

    private async Task<Guid> TabelaComExtras()
    {
        await using var db = _banco.NovoContexto();
        return (await new TabelasPlcService(db).SalvarAsync(PedidoTabela("Com extras", comExtras: true)))!.Id;
    }

    [Fact]
    public async Task CamposOpcionais_SoEntramNaMedicaoOsEscolhidos()
    {
        var tabela = await TabelaComExtras();

        var r = await Iniciar(Pedido() with { TabelaPlcId = tabela, CamposOpcionais = ["soda"] });

        await using var db = _banco.NovoContexto();
        var c = await Servico(db).CarregarAsync(r.Iniciado!.AcompanhamentoId);
        var extras = c.Configuracao.Tabela.Linhas.Where(l => l.Uso == UsoPlc.SoMostrar).Select(l => l.Texto);
        Assert.Equal(new[] { "Soda", "Energia" }, extras); // o obrigatório vai sempre

        await Finalizar(r.Iniciado!.AcompanhamentoId);
        await using var verificacao = _banco.NovoContexto();
        var u = await Servico(verificacao).UltimaConfiguracaoAsync(_maquinaLinha);
        Assert.Equal(new[] { "Soda" }, u!.CamposOpcionais);
    }

    [Fact]
    public async Task CamposOpcionais_SemEscolher_NenhumOpcionalEColetado()
    {
        var r = await Iniciar(Pedido() with { TabelaPlcId = await TabelaComExtras() });

        await using var db = _banco.NovoContexto();
        var c = await Servico(db).CarregarAsync(r.Iniciado!.AcompanhamentoId);
        Assert.Equal(new[] { "Energia" }, c.Configuracao.Tabela.Linhas.Where(l => l.Uso == UsoPlc.SoMostrar).Select(l => l.Texto));
    }

    // ---------------------------------------------------------------
    // Campos extras gravados
    // ---------------------------------------------------------------

    [Fact]
    public async Task CamposExtras_ViramCamposDeColetaDaMaquina_MarcadosNaSessao()
    {
        Guid existente;
        await using (var db = _banco.NovoContexto())
        {
            // "Energia" já existe na máquina (cadastrado para o Manual), com outra caixa.
            var campo = new CampoMaquina { Id = Guid.NewGuid(), MaquinaId = _maquinaCatalogo, Nome = "ENERGIA", Unidade = "kWh", Ordem = 3 };
            db.Add(campo);
            await db.SaveChangesAsync();
            existente = campo.Id;
        }

        var r = await Iniciar(Pedido() with { TabelaPlcId = await TabelaComExtras(), CamposOpcionais = ["Soda"] });

        await using var verificacao = _banco.NovoContexto();
        var campos = await verificacao.CamposMaquina.Where(c => c.MaquinaId == _maquinaCatalogo).OrderBy(c => c.Ordem).ToListAsync();
        Assert.Equal(new[] { "ENERGIA", "Soda" }, campos.Select(c => c.Nome)); // reaproveitou um, criou o outro no fim; a água não foi escolhida
        Assert.Equal(new[] { 3, 4 }, campos.Select(c => c.Ordem));

        var marcados = await verificacao.SessoesCampo.Where(sc => sc.SessaoId == r.Iniciado!.SessaoId).Select(sc => sc.CampoMaquinaId).ToListAsync();
        Assert.Equal(campos.Select(c => c.Id).Order(), marcados.Order());

        var c = await Servico(verificacao).CarregarAsync(r.Iniciado!.AcompanhamentoId);
        Assert.Equal(existente, c.Configuracao.CamposPorLinha["Energia"]);
        Assert.Equal(2, c.Configuracao.CamposPorLinha.Count);
    }

    [Fact]
    public async Task Consolidar_GravaUmaLeituraExtraPorCampo_NaSessaoDoDia()
    {
        var r = await Iniciar(Pedido() with { TabelaPlcId = await TabelaComExtras(), CamposOpcionais = ["Soda"] });
        Guid soda, energia;
        await using (var db = _banco.NovoContexto())
        {
            var campos = (await Servico(db).CarregarAsync(r.Iniciado!.AcompanhamentoId)).Configuracao.CamposPorLinha;
            (soda, energia) = (campos["Soda"], campos["Energia"]);
        }

        var instante = T0.UtcDateTime.AddMinutes(5);
        await using (var db = _banco.NovoContexto())
        {
            await new GravadorColetaPlc(db, new RegistradorColeta(db)).ConsolidarAsync(
                r.Iniciado!.AcompanhamentoId, instante, ProducaoPendente.Nenhuma, new PosicaoColetaPlc(instante, 100, null),
                [new LeituraExtraPlc(soda, 12.5m), new LeituraExtraPlc(energia, 340m)]);
        }

        await using var verificacao = _banco.NovoContexto();
        // Ordenado na memória: o SQLite não ordena coluna decimal.
        var leituras = (await verificacao.LeiturasExtra.ToListAsync()).OrderBy(l => l.Valor).ToList();
        Assert.Equal(new[] { (soda, 12.5m), (energia, 340m) }, leituras.Select(l => (l.CampoMaquinaId, l.Valor)));
        Assert.All(leituras, l => Assert.Equal((r.Iniciado!.SessaoId, instante), (l.SessaoId, l.Hora)));
        Assert.Equal(2, await verificacao.SessoesCampo.CountAsync()); // já estavam marcados: não duplica
    }

    [Fact]
    public async Task Consolidar_SemCamposExtras_NaoGravaLeituraExtra()
    {
        var r = await Iniciar();

        await using (var db = _banco.NovoContexto())
        {
            await new GravadorColetaPlc(db, new RegistradorColeta(db)).ConsolidarAsync(
                r.Iniciado!.AcompanhamentoId, T0.UtcDateTime.AddMinutes(5), ProducaoPendente.Nenhuma, new PosicaoColetaPlc(T0.UtcDateTime, 100, null));
        }

        await using var verificacao = _banco.NovoContexto();
        Assert.Empty(verificacao.LeiturasExtra);
        Assert.Empty(verificacao.CamposMaquina);
    }

    [Fact]
    public async Task CampoOpcionalQueATabelaNaoTem_ERecusado()
    {
        var erro = await Recusa(Pedido() with { TabelaPlcId = await TabelaComExtras(), CamposOpcionais = ["CO2"] });

        Assert.Contains("CO2", erro);
        Assert.DoesNotContain("Parameter", erro);
    }
}
