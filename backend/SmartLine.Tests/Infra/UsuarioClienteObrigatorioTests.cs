using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Enums;
using SmartLine.Core.Interfaces;
using SmartLine.Infrastructure.Repositories;

namespace SmartLine.Tests.Infra;

/// <summary>
/// Auditor e Cliente trabalham dentro de um cliente — é dele que saem as linhas que eles
/// enxergam. Administrador e Desenvolvedor atendem todos e podem ficar sem.
/// </summary>
public class UsuarioClienteObrigatorioTests : IDisposable
{
    private readonly BancoEmMemoria _banco = new();
    private readonly Guid _cliente = Guid.NewGuid();

    public UsuarioClienteObrigatorioTests()
    {
        using var db = _banco.NovoContexto();
        db.Clientes.Add(new Cliente { Id = _cliente, Nome = "Cervejaria X", Ativo = true });
        db.SaveChanges();
    }

    public void Dispose() => _banco.Dispose();

    private ConfiguracaoService Servico(SmartLine.Infrastructure.Data.SmartLineDbContext db) => new(db, new RegrasPadraoService(db));

    private async Task<UsuarioConfDto> Criar(string nivel, string? clienteId, string login = "novo")
    {
        await using var db = _banco.NovoContexto();
        return await Servico(db).CriarUsuarioAsync(
            new CriarUsuarioRequest("Nome", login, "123", nivel, clienteId), chamadorDesenvolvedor: true);
    }

    [Theory]
    [InlineData("Auditor")]
    [InlineData("Cliente")]
    public async Task SemCliente_NaoCria(string nivel)
    {
        var erro = await Assert.ThrowsAsync<ClienteObrigatorioException>(() => Criar(nivel, null));

        Assert.Contains(nivel, erro.Message);
        await using var db = _banco.NovoContexto();
        Assert.Empty(db.Usuarios);
    }

    [Theory]
    [InlineData("Auditor")]
    [InlineData("Cliente")]
    public async Task ComCliente_Cria(string nivel)
    {
        var criado = await Criar(nivel, _cliente.ToString());

        Assert.Equal(_cliente.ToString(), criado.ClienteId);
    }

    [Theory]
    [InlineData("Administrador")]
    [InlineData("Desenvolvedor")]
    public async Task AdministradorEDesenvolvedor_PodemFicarSemCliente(string nivel)
    {
        var criado = await Criar(nivel, null);

        Assert.Null(criado.ClienteId);
    }

    [Fact]
    public async Task ClienteQueNaoExiste_NaoCria()
    {
        await Assert.ThrowsAsync<ClienteObrigatorioException>(() => Criar("Auditor", Guid.NewGuid().ToString()));
    }

    [Fact]
    public async Task VirarAuditorSemCliente_NaoSalva_EOUsuarioContinuaComoEstava()
    {
        var admin = await Criar("Administrador", null, "admin");
        var id = Guid.Parse(admin.Id);

        await using (var db = _banco.NovoContexto())
        {
            await Assert.ThrowsAsync<ClienteObrigatorioException>(() => Servico(db).EditarUsuarioAsync(
                id, new EditarUsuarioRequest("Nome", "admin", null, "Auditor", true, null), chamadorDesenvolvedor: true));
        }

        await using var ctx = _banco.NovoContexto();
        Assert.Equal(NivelUsuario.Administrador, ctx.Usuarios.Single(u => u.Id == id).Nivel);
    }

    [Fact]
    public async Task VirarAuditorComCliente_Salva()
    {
        var admin = await Criar("Administrador", null, "admin");

        await using (var db = _banco.NovoContexto())
        {
            await Servico(db).EditarUsuarioAsync(Guid.Parse(admin.Id),
                new EditarUsuarioRequest("Nome", "admin", null, "Auditor", true, _cliente.ToString()), chamadorDesenvolvedor: true);
        }

        await using var ctx = _banco.NovoContexto();
        var salvo = ctx.Usuarios.Single();
        Assert.Equal((NivelUsuario.Auditor, (Guid?)_cliente), (salvo.Nivel, salvo.ClienteId));
    }
}
