using SmartLine.Core.Interfaces;
using SmartLine.Infrastructure.Repositories;

namespace SmartLine.Tests.Infra;

/// <summary>
/// O caderninho de instalações do suporte (Desenvolvedor → Licença): guarda identificação e MAC,
/// e devolve a chave e a senha do Desenvolvedor derivadas do MAC — sem guardar senha no banco.
/// </summary>
public class InstalacoesRegistradasServiceTests : IDisposable
{
    private readonly BancoEmMemoria _banco = new();

    public void Dispose() => _banco.Dispose();

    private InstalacoesRegistradasService Servico(SmartLine.Infrastructure.Data.SmartLineDbContext db) =>
        new(db, new LicencaService(db));

    private async Task<InstalacaoRegistradaDto> Salvar(string identificacao, string mac, string? observacoes = null, string? id = null)
    {
        await using var db = _banco.NovoContexto();
        return await Servico(db).SalvarAsync(new SalvarInstalacaoRequest(id, identificacao, mac, observacoes));
    }

    private async Task<IList<InstalacaoRegistradaDto>> Listar()
    {
        await using var db = _banco.NovoContexto();
        return await Servico(db).ListarAsync();
    }

    [Fact]
    public async Task Salva_NormalizandoOMac_EDerivaChaveESenha()
    {
        var salva = await Salvar("Cervejaria X — PC servidor", "00-11-22-33-44-aa", "instalado em 10/2026");

        // MAC guardado no formato que gera a chave: 12 hexadecimais em maiúsculas
        Assert.Equal("0011223344AA", salva.MacAddress);

        await using var db = _banco.NovoContexto();
        var licenca = new LicencaService(db);
        Assert.Equal(licenca.GerarChaveEsperada("0011223344AA"), salva.Chave);
        Assert.Equal(licenca.GerarSenhaDesenvolvedor("0011223344AA"), salva.SenhaDesenvolvedor);

        // Nada de senha no banco: só identificação, MAC e observações
        var guardada = db.InstalacoesRegistradas.Single();
        Assert.Equal(("Cervejaria X — PC servidor", "0011223344AA", "instalado em 10/2026"),
            (guardada.Identificacao, guardada.MacAddress, guardada.Observacoes));
    }

    [Fact]
    public async Task MacForaDoFormato_NaoSalva()
    {
        await Assert.ThrowsAsync<MacInvalidoException>(() => Salvar("PC do laboratório", "00-11-22"));
        Assert.Empty(await Listar());
    }

    [Fact]
    public async Task MesmoMacDeOutroJeito_NaoEntraDuasVezes()
    {
        await Salvar("PC servidor", "0011223344AA");

        var erro = await Assert.ThrowsAsync<MacJaRegistradoException>(() => Salvar("Mesmo PC, outro nome", "00:11:22:33:44:aa"));

        Assert.Contains("PC servidor", erro.Message);
        Assert.Single(await Listar());
    }

    [Fact]
    public async Task Editar_TrocaNomeEObservacoes_MantendoOMac()
    {
        var salva = await Salvar("PC servidor", "0011223344AA");

        var editada = await Salvar("Cervejaria X — servidor", "0011223344AA", "trocou de sala", salva.Id);

        Assert.Equal((salva.Id, "Cervejaria X — servidor", "trocou de sala", salva.Chave),
            (editada.Id, editada.Identificacao, editada.Observacoes, editada.Chave));
        Assert.Single(await Listar());
    }

    [Fact]
    public async Task SemIdentificacao_UsaOMacComoNome()
    {
        var salva = await Salvar("   ", "0011223344AA");

        Assert.Equal("00-11-22-33-44-AA", salva.Identificacao);
    }

    [Fact]
    public async Task ListaEmOrdemAlfabetica_ERemove()
    {
        await Salvar("Zelândia", "0011223344AA");
        await Salvar("Alfa", "0011223344BB");

        Assert.Equal(new[] { "Alfa", "Zelândia" }, (await Listar()).Select(i => i.Identificacao));

        var alfa = (await Listar()).First();
        await using (var db = _banco.NovoContexto())
            await Servico(db).RemoverAsync(Guid.Parse(alfa.Id));

        Assert.Equal("Zelândia", Assert.Single(await Listar()).Identificacao);
    }
}
