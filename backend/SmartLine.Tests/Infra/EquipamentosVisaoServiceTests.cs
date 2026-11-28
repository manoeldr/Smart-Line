using Microsoft.EntityFrameworkCore;
using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Interfaces;
using SmartLine.Infrastructure.Repositories;
using static SmartLine.Tests.Infra.CenarioColeta;

namespace SmartLine.Tests.Infra;

/// <summary>
/// Cadastro dos equipamentos de visão. O cenário já tem uma Enchedora na Linha 1 do
/// cliente "Cliente" (<see cref="CenarioColeta.MaquinaLinha"/>).
/// </summary>
public class EquipamentosVisaoServiceTests : IDisposable
{
    private readonly CenarioColeta _c = new();

    public void Dispose() => _c.Dispose();

    private async Task<T> Com<T>(Func<EquipamentosVisaoService, Task<T>> acao)
    {
        await using var db = _c.Banco.NovoContexto();
        return await acao(new EquipamentosVisaoService(db, _c.Tempo));
    }

    private Task<ResultadoCadastro<EquipamentoVisaoDto>> Adicionar(
        string? codigo, string? nome = null, Guid? maquinaLinha = null, string? endereco = null, string? chave = null) =>
        Com(s => s.AdicionarAsync(new SalvarEquipamentoVisaoRequest(codigo, nome, maquinaLinha, endereco, chave)));

    private string? ChaveGravada(Guid id)
    {
        using var db = _c.Banco.NovoContexto();
        return db.EquipamentosVisao.AsNoTracking().Single(e => e.Id == id).ChaveSistema;
    }

    [Fact]
    public async Task Adicionar_GravaCodigoCanonico_ComAMaquinaEOEnderecoLimpo()
    {
        var r = await Adicionar(" visao-01 ", "  Saída da enchedora  ", _c.MaquinaLinha, " http://192.168.10.50:8080/ ", " segredo ");

        Assert.True(r.Sucesso, r.Erro);
        var e = r.Valor!;
        Assert.Equal(("VISAO-01", "Saída da enchedora", "http://192.168.10.50:8080"), (e.Codigo, e.Nome, e.EnderecoSistema));
        Assert.Equal(("Enchedora", "Linha 1", "Cliente"), (e.Maquina, e.Linha, e.Cliente));
        Assert.True(e.TemChaveSistema);
        Assert.Equal(T0.UtcDateTime, e.CriadoEm);
        Assert.Null(e.UltimaLeituraEm);
        Assert.Equal("segredo", ChaveGravada(e.Id));
    }

    [Fact]
    public async Task Adicionar_SoComOCodigo_FicaSemMaquinaESemEndereco()
    {
        var r = await Adicionar("VISAO-02");

        Assert.True(r.Sucesso, r.Erro);
        Assert.Null(r.Valor!.MaquinaLinhaId);
        Assert.Null(r.Valor.Maquina);
        Assert.Null(r.Valor.EnderecoSistema);
        Assert.False(r.Valor.TemChaveSistema);
    }

    [Theory]
    [InlineData(null, "Informe o código")]
    [InlineData("  ", "Informe o código")]
    [InlineData("VISÃO 01", "Código inválido")]
    [InlineData("VISAO-01", "Já existe um equipamento cadastrado com o código VISAO-01")]
    [InlineData("visao-01", "Já existe um equipamento cadastrado com o código VISAO-01")]
    public async Task Adicionar_Recusa(string? codigo, string erro)
    {
        await Adicionar("VISAO-01");

        var r = await Adicionar(codigo);

        Assert.False(r.Sucesso);
        Assert.Contains(erro, r.Erro);
    }

    [Fact]
    public async Task Adicionar_EnderecoQueNaoEhHttp_OuMaquinaQueNaoExiste_Recusa()
    {
        var endereco = await Adicionar("VISAO-03", endereco: "192.168.10.50");
        var maquina = await Adicionar("VISAO-03", maquinaLinha: Guid.NewGuid());

        Assert.Contains("Endereço inválido", endereco.Erro);
        Assert.Contains("não existe", maquina.Erro);
        Assert.Empty(await Com(s => s.ListarAsync()));
    }

    [Fact]
    public async Task Editar_ChaveNulaMantem_VaziaRemove_PreenchidaTroca()
    {
        var id = (await Adicionar("VISAO-01", chave: "antiga")).Valor!.Id;

        await Com(s => s.EditarAsync(id, new SalvarEquipamentoVisaoRequest("VISAO-01", "Com nome", null, null, null)));
        Assert.Equal("antiga", ChaveGravada(id));

        await Com(s => s.EditarAsync(id, new SalvarEquipamentoVisaoRequest("VISAO-01", null, null, null, "nova")));
        Assert.Equal("nova", ChaveGravada(id));

        var r = await Com(s => s.EditarAsync(id, new SalvarEquipamentoVisaoRequest("VISAO-01", null, null, null, "")));
        Assert.Null(ChaveGravada(id));
        Assert.False(r.Valor!.TemChaveSistema);
    }

    [Fact]
    public async Task Editar_TrocaOCodigo_MasNaoParaOCodigoDeOutro()
    {
        var id = (await Adicionar("VISAO-01")).Valor!.Id;
        await Adicionar("VISAO-02");

        var troca = await Com(s => s.EditarAsync(id, new SalvarEquipamentoVisaoRequest("visao-09", null, null, null, null)));
        var repetido = await Com(s => s.EditarAsync(id, new SalvarEquipamentoVisaoRequest("VISAO-02", null, null, null, null)));
        var inexistente = await Com(s => s.EditarAsync(Guid.NewGuid(), new SalvarEquipamentoVisaoRequest("VISAO-05", null, null, null, null)));

        Assert.Equal("VISAO-09", troca.Valor!.Codigo);
        Assert.Contains("Já existe", repetido.Erro);
        Assert.True(inexistente.NaoEncontrado);
    }

    [Fact]
    public async Task Listar_PeloCodigo_ComAUltimaLeituraDeCadaUm()
    {
        await Adicionar("VISAO-02");
        var id = (await Adicionar("VISAO-01")).Valor!.Id;
        await using (var db = _c.Banco.NovoContexto())
        {
            db.LeiturasVisao.AddRange(
                new LeituraVisao { Id = Guid.NewGuid(), EquipamentoVisaoId = id, Horario = Em(5), RecebidaEm = Em(5), Contadores = "{}" },
                new LeituraVisao { Id = Guid.NewGuid(), EquipamentoVisaoId = id, Horario = Em(10), RecebidaEm = Em(10), Contadores = "{}" });
            await db.SaveChangesAsync();
        }

        var lista = await Com(s => s.ListarAsync());

        Assert.Equal(new[] { "VISAO-01", "VISAO-02" }, lista.Select(e => e.Codigo));
        Assert.Equal(Em(10), lista[0].UltimaLeituraEm);
        Assert.Null(lista[1].UltimaLeituraEm);
    }

    [Fact]
    public async Task Remover_ApagaOEquipamentoEAsLeiturasDele()
    {
        var id = (await Adicionar("VISAO-01")).Valor!.Id;
        await using (var db = _c.Banco.NovoContexto())
        {
            db.LeiturasVisao.Add(new LeituraVisao { Id = Guid.NewGuid(), EquipamentoVisaoId = id, Horario = Em(5), RecebidaEm = Em(5), Contadores = "{}" });
            await db.SaveChangesAsync();
        }

        var r = await Com(s => s.RemoverAsync(id));
        var deNovo = await Com(s => s.RemoverAsync(id));

        Assert.True(r.Sucesso);
        Assert.True(deNovo.NaoEncontrado);
        await using var verificacao = _c.Banco.NovoContexto();
        Assert.Empty(await verificacao.EquipamentosVisao.ToListAsync());
        Assert.Empty(await verificacao.LeiturasVisao.ToListAsync());
    }
}
