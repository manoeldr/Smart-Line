using Microsoft.EntityFrameworkCore;
using SmartLine.Core.Interfaces;
using SmartLine.Core.Plc;
using SmartLine.Infrastructure.Repositories;

namespace SmartLine.Tests.Infra;

/// <summary>
/// Cadastro das tabelas de PLC (Configurações → Tabelas de PLC): criar, editar, copiar, excluir
/// e a tabela padrão que acompanha o sistema.
/// </summary>
public class TabelasPlcServiceTests : IDisposable
{
    private readonly BancoEmMemoria _banco = new();

    public void Dispose() => _banco.Dispose();

    private static readonly LinhaTabelaPlcDto Falha = new("Falha", true, TipoDadoPlc.Bool, 0, 2, UsoPlc.ParadaInterna);
    private static readonly LinhaTabelaPlcDto SemProduto = new("Sem produto", true, TipoDadoPlc.Bool, 0, 1, UsoPlc.ParadaExterna);
    private static readonly LinhaTabelaPlcDto Rodando = new("Rodando", true, TipoDadoPlc.Bool, 0, 0, UsoPlc.Rodando);
    private static readonly LinhaTabelaPlcDto Limpeza = new("Limpeza", true, TipoDadoPlc.Int, 10, null, UsoPlc.ParadaProgramada, Valor: 7);
    private static readonly LinhaTabelaPlcDto Contador = new("Garrafas", true, TipoDadoPlc.DInt, 2, null, UsoPlc.Producao);
    private static readonly LinhaTabelaPlcDto Agua = new("Consumo de água", false, TipoDadoPlc.Real, 6, null, UsoPlc.SoMostrar);

    private static SalvarTabelaPlcRequest Pedido(string nome = "Enchedora X", Guid? id = null,
        IReadOnlyList<LinhaTabelaPlcDto>? linhas = null, int numeroDb = 200) =>
        new(id, nome, numeroDb, linhas ?? [Falha, SemProduto, Limpeza, Rodando, Contador, Agua]);

    private async Task<TabelaPlcDto?> Salvar(SalvarTabelaPlcRequest pedido)
    {
        await using var db = _banco.NovoContexto();
        return await new TabelasPlcService(db).SalvarAsync(pedido);
    }

    private async Task<IReadOnlyList<TabelaPlcDto>> Listar()
    {
        await using var db = _banco.NovoContexto();
        return await new TabelasPlcService(db).ListarAsync();
    }

    // ---------------------------------------------------------------
    // Tabela padrão
    // ---------------------------------------------------------------

    [Fact]
    public async Task BancoSemTabela_GanhaATabelaDaSanmartin()
    {
        await using (var db = _banco.NovoContexto())
            Assert.True(await new TabelasPlcService(db).GarantirPadraoAsync());

        var tabela = Assert.Single(await Listar());
        Assert.Equal(TabelaPlcPadrao.NomeSanmartin, tabela.Nome);
        Assert.Equal(15000, tabela.NumeroDb);
        Assert.Equal(18, tabela.Linhas.Count);
        Assert.Equal("Emergência", tabela.Linhas[0].Texto);
        Assert.Equal("Código da falha", tabela.Linhas[^1].Texto);

        // Parada, Preparada e Ociosa esperam o usuário dizer como usar.
        Assert.False(tabela.ProntaParaMedir);
    }

    [Fact]
    public async Task HavendoQualquerTabela_APadraoNaoEhCriada()
    {
        await Salvar(Pedido());

        await using (var db = _banco.NovoContexto())
            Assert.False(await new TabelasPlcService(db).GarantirPadraoAsync());

        Assert.Equal("Enchedora X", Assert.Single(await Listar()).Nome);
    }

    [Fact]
    public async Task PadraoExcluida_NaoVoltaSozinha_EnquantoHouverOutraTabela()
    {
        await using (var db = _banco.NovoContexto())
            await new TabelasPlcService(db).GarantirPadraoAsync();
        var padrao = Assert.Single(await Listar());
        await Salvar(Pedido());

        await using (var db = _banco.NovoContexto())
        {
            var servico = new TabelasPlcService(db);
            Assert.True(await servico.ExcluirAsync(padrao.Id));
            Assert.False(await servico.GarantirPadraoAsync());
        }

        Assert.Equal("Enchedora X", Assert.Single(await Listar()).Nome);
    }

    // ---------------------------------------------------------------
    // Criar e editar
    // ---------------------------------------------------------------

    [Fact]
    public async Task Cria_GuardandoODbEAsLinhasNaOrdemInformada()
    {
        var criada = await Salvar(Pedido("  Enchedora X  "));

        Assert.NotNull(criada);
        Assert.Equal("Enchedora X", criada.Nome);
        Assert.True(criada.ProntaParaMedir);
        Assert.Equal(200, criada.NumeroDb);
        Assert.Equal(new[] { Falha, SemProduto, Limpeza, Rodando, Contador, Agua }, criada.Linhas);
        Assert.Equal(7, criada.Linhas[2].Valor); // sinal lido de um número guarda o valor
    }

    [Fact]
    public async Task Edita_SubstituindoOConteudo_ERespeitandoANovaOrdem()
    {
        var criada = await Salvar(Pedido());

        // Outra ordem (o usuário arrastou), uma linha a mais, uma a menos e outro DB.
        var limpeza = new LinhaTabelaPlcDto("Limpeza", true, TipoDadoPlc.Bool, 0, 3, UsoPlc.ParadaProgramada);
        var editada = await Salvar(Pedido("Enchedora Y", criada!.Id, [Rodando, SemProduto, Falha, limpeza], numeroDb: 201));

        Assert.Equal(criada.Id, editada!.Id);
        Assert.Equal("Enchedora Y", editada.Nome);
        Assert.Equal(201, editada.NumeroDb);
        Assert.Equal(new[] { Rodando, SemProduto, Falha, limpeza }, editada.Linhas);

        await using var db = _banco.NovoContexto();
        Assert.Equal(1, await db.TabelasPlc.CountAsync());
        Assert.Equal(4, await db.TabelasPlcLinhas.CountAsync());
    }

    [Fact]
    public async Task Edita_TabelaQueNaoExiste_DevolveNulo()
    {
        Assert.Null(await Salvar(Pedido(id: Guid.NewGuid())));
    }

    [Fact]
    public async Task TabelaInvalida_ERecusada_ComAMensagemParaATela()
    {
        var semRodando = Pedido(linhas: [Falha]);

        var erro = await Assert.ThrowsAsync<TabelaPlcInvalidaException>(() => Salvar(semRodando));

        Assert.Equal("Pelo menos uma linha precisa ser usada como Rodando.", erro.Message);
        Assert.Empty(await Listar());
    }

    [Fact]
    public async Task LinhaAindaSemUsarComo_PodeSerGuardada_MasATabelaNaoFicaPronta()
    {
        var criada = await Salvar(Pedido(linhas: [Rodando, Falha with { Uso = null }]));

        Assert.False(criada!.ProntaParaMedir);
        Assert.Null(criada.Linhas[1].Uso);
    }

    [Fact]
    public async Task NomeRepetido_ERecusado_SemDiferenciarMaiusculas()
    {
        await Salvar(Pedido("Enchedora X"));

        var erro = await Assert.ThrowsAsync<TabelaPlcInvalidaException>(() => Salvar(Pedido("ENCHEDORA X")));

        Assert.Contains("Já existe", erro.Message);
    }

    [Fact]
    public async Task EditarMantendoOProprioNome_NaoContaComoRepetido()
    {
        var criada = await Salvar(Pedido("Enchedora X"));

        var editada = await Salvar(Pedido("Enchedora X", criada!.Id));

        Assert.NotNull(editada);
    }

    [Fact]
    public async Task NomeLongoDemais_ERecusado()
    {
        var nome = new string('x', LimitesTabelaPlc.TamanhoMaximoNome + 1);

        await Assert.ThrowsAsync<TabelaPlcInvalidaException>(() => Salvar(Pedido(nome)));
    }

    // ---------------------------------------------------------------
    // Copiar e excluir
    // ---------------------------------------------------------------

    [Fact]
    public async Task Copia_CriaOutraTabelaIgual_ComNomeDeCopia()
    {
        var origem = await Salvar(Pedido("Enchedora X"));

        TabelaPlcDto? copia, segunda;
        await using (var db = _banco.NovoContexto())
        {
            var servico = new TabelasPlcService(db);
            copia = await servico.CopiarAsync(origem!.Id);
            segunda = await servico.CopiarAsync(origem.Id);
        }

        Assert.Equal("Enchedora X (cópia)", copia!.Nome);
        Assert.Equal("Enchedora X (cópia 2)", segunda!.Nome);
        Assert.NotEqual(origem.Id, copia.Id);
        Assert.Equal(origem.NumeroDb, copia.NumeroDb);
        Assert.Equal(origem.Linhas, copia.Linhas);
        Assert.Equal(3, (await Listar()).Count);
    }

    [Fact]
    public async Task CopiaDaPadrao_LevaAsLinhasAindaSemUsarComo()
    {
        await using (var db = _banco.NovoContexto())
            await new TabelasPlcService(db).GarantirPadraoAsync();
        var padrao = Assert.Single(await Listar());

        await using var db2 = _banco.NovoContexto();
        var copia = await new TabelasPlcService(db2).CopiarAsync(padrao.Id);

        Assert.False(copia!.ProntaParaMedir);
        Assert.Equal(3, copia.Linhas.Count(l => l.Uso is null));
    }

    [Fact]
    public async Task Copia_DeTabelaQueNaoExiste_DevolveNulo()
    {
        await using var db = _banco.NovoContexto();

        Assert.Null(await new TabelasPlcService(db).CopiarAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task Exclui_ATabelaEAsLinhasDela()
    {
        var criada = await Salvar(Pedido());

        await using (var db = _banco.NovoContexto())
        {
            var servico = new TabelasPlcService(db);
            Assert.True(await servico.ExcluirAsync(criada!.Id));
            Assert.False(await servico.ExcluirAsync(criada.Id));
        }

        await using var verificacao = _banco.NovoContexto();
        Assert.Equal(0, await verificacao.TabelasPlc.CountAsync());
        Assert.Equal(0, await verificacao.TabelasPlcLinhas.CountAsync());
    }

    [Fact]
    public async Task Lista_VemPorNome()
    {
        await Salvar(Pedido("Rotuladora"));
        await Salvar(Pedido("enchedora"));
        await Salvar(Pedido("Paletizadora"));

        Assert.Equal(new[] { "enchedora", "Paletizadora", "Rotuladora" }, (await Listar()).Select(t => t.Nome));
    }
}
