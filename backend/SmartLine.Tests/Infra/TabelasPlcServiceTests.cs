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

    private static SalvarTabelaPlcRequest Pedido(string nome = "Enchedora X", Guid? id = null,
        IReadOnlyList<StatusTabelaPlcDto>? status = null) =>
        new(
            id,
            nome,
            LeituraStatusPlc.PorValor,
            [
                new DadoTabelaPlcDto(DadoPlc.Status, TipoDadoPlc.Int, 0, null),
                new DadoTabelaPlcDto(DadoPlc.ContadorProducao, TipoDadoPlc.DInt, 2, null)
            ],
            status ??
            [
                new StatusTabelaPlcDto(3, "Falha", ContaComoPlc.ParadaInterna),
                new StatusTabelaPlcDto(2, "Sem produto", ContaComoPlc.ParadaExterna),
                new StatusTabelaPlcDto(1, "Rodando", ContaComoPlc.Rodando)
            ]);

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
        Assert.Equal(LeituraStatusPlc.PorBit, tabela.LeituraStatus);
        Assert.Equal(5, tabela.Dados.Count);
        Assert.Equal(14, tabela.Status.Count);
        Assert.Equal("Emergência", tabela.Status[0].Texto);
        Assert.Equal("Operando", tabela.Status[^1].Texto);

        // Parada, Preparada e Ociosa esperam o usuário dizer como contam.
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
    public async Task Cria_GuardandoDadosEStatusNaOrdemInformada()
    {
        var criada = await Salvar(Pedido("  Enchedora X  "));

        Assert.NotNull(criada);
        Assert.Equal("Enchedora X", criada.Nome);
        Assert.True(criada.ProntaParaMedir);
        Assert.Equal(new[] { "Falha", "Sem produto", "Rodando" }, criada.Status.Select(s => s.Texto));

        var dado = criada.Dados.Single(d => d.Dado == DadoPlc.ContadorProducao);
        Assert.Equal(TipoDadoPlc.DInt, dado.Tipo);
        Assert.Equal(2, dado.Endereco);
    }

    [Fact]
    public async Task Edita_SubstituindoOConteudo_ERespeitandoANovaOrdem()
    {
        var criada = await Salvar(Pedido());

        // Mesmo conteúdo com a ordem invertida (o usuário arrastou) e um status a mais.
        var editada = await Salvar(Pedido("Enchedora Y", criada!.Id,
        [
            new StatusTabelaPlcDto(1, "Rodando", ContaComoPlc.Rodando),
            new StatusTabelaPlcDto(2, "Sem produto", ContaComoPlc.ParadaExterna),
            new StatusTabelaPlcDto(3, "Falha", ContaComoPlc.ParadaInterna),
            new StatusTabelaPlcDto(4, "Limpeza", ContaComoPlc.ParadaProgramada)
        ]));

        Assert.Equal(criada.Id, editada!.Id);
        Assert.Equal("Enchedora Y", editada.Nome);
        Assert.Equal(new[] { "Rodando", "Sem produto", "Falha", "Limpeza" }, editada.Status.Select(s => s.Texto));

        await using var db = _banco.NovoContexto();
        Assert.Equal(1, await db.TabelasPlc.CountAsync());
        Assert.Equal(4, await db.TabelasPlcStatus.CountAsync());
        Assert.Equal(2, await db.TabelasPlcDados.CountAsync());
    }

    [Fact]
    public async Task Edita_TabelaQueNaoExiste_DevolveNulo()
    {
        Assert.Null(await Salvar(Pedido(id: Guid.NewGuid())));
    }

    [Fact]
    public async Task TabelaInvalida_ERecusada_ComAMensagemParaATela()
    {
        var semRodando = Pedido(status: [new StatusTabelaPlcDto(3, "Falha", ContaComoPlc.ParadaInterna)]);

        var erro = await Assert.ThrowsAsync<TabelaPlcInvalidaException>(() => Salvar(semRodando));

        Assert.Equal("Pelo menos um status precisa contar como Rodando.", erro.Message);
        Assert.Empty(await Listar());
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
        Assert.Equal(origem.LeituraStatus, copia.LeituraStatus);
        Assert.Equal(origem.Dados, copia.Dados);
        Assert.Equal(origem.Status, copia.Status);
        Assert.Equal(3, (await Listar()).Count);
    }

    [Fact]
    public async Task CopiaDaPadrao_LevaOsStatusAindaSemClassificacao()
    {
        await using (var db = _banco.NovoContexto())
            await new TabelasPlcService(db).GarantirPadraoAsync();
        var padrao = Assert.Single(await Listar());

        await using var db2 = _banco.NovoContexto();
        var copia = await new TabelasPlcService(db2).CopiarAsync(padrao.Id);

        Assert.False(copia!.ProntaParaMedir);
        Assert.Equal(3, copia.Status.Count(s => s.ContaComo is null));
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
        Assert.Equal(0, await verificacao.TabelasPlcDados.CountAsync());
        Assert.Equal(0, await verificacao.TabelasPlcStatus.CountAsync());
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
