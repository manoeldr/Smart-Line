using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Enums;
using SmartLine.Core.Interfaces;
using SmartLine.Infrastructure.Repositories;

namespace SmartLine.Tests.Infra;

/// <summary>
/// Os usuários garantidos na subida do backend. É o que faz uma instalação nova (o banco do
/// pacote nasce vazio) abrir com alguém para entrar.
/// </summary>
public class UsuariosPadraoServiceTests : IDisposable
{
    private readonly BancoEmMemoria _banco = new();

    public void Dispose() => _banco.Dispose();

    private async Task<UsuariosPadraoResultado> Garantir()
    {
        await using var db = _banco.NovoContexto();
        return await new UsuariosPadraoService(db).GarantirAsync();
    }

    private List<Usuario> Usuarios()
    {
        using var db = _banco.NovoContexto();
        return [.. db.Usuarios];
    }

    [Fact]
    public async Task BancoVazio_CriaAdministradorEDesenvolvedor()
    {
        var resultado = await Garantir();

        Assert.Equal((true, true, false, false),
            (resultado.AdministradorCriado, resultado.DesenvolvedorCriado, resultado.AdministradorComSenhaPadrao, resultado.SemAdministrador));

        var usuarios = Usuarios();
        var admin = Assert.Single(usuarios, u => u.Nivel == NivelUsuario.Administrador);
        Assert.Equal((AdministradorInicial.Login, true), (admin.Login, admin.Ativo));
        // A senha inicial tem que valer de verdade no login (hash BCrypt, não texto puro)
        Assert.True(BCrypt.Net.BCrypt.Verify(AdministradorInicial.Senha, admin.SenhaHash));

        var dev = Assert.Single(usuarios, u => u.Nivel == NivelUsuario.Desenvolvedor);
        Assert.Equal("desenvolvedor", dev.Login);
        // A senha do Desenvolvedor é derivada do segredo da licença: o que está no banco não é
        // nem um hash BCrypt (que sempre começa com "$2"), é um texto explicando isso.
        Assert.DoesNotContain("$2", dev.SenhaHash);
    }

    [Fact]
    public async Task SubirDeNovo_NaoDuplicaNemMexeNoQueExiste()
    {
        await Garantir();
        using (var db = _banco.NovoContexto())
        {
            // O cliente trocou a senha e o nome do admin, como a gente pede que faça
            var criado = db.Usuarios.Single(u => u.Nivel == NivelUsuario.Administrador);
            criado.Nome = "Manoel";
            criado.SenhaHash = BCrypt.Net.BCrypt.HashPassword("outra-senha");
            db.SaveChanges();
        }

        var resultado = await Garantir();

        Assert.Equal((false, false, false, false),
            (resultado.AdministradorCriado, resultado.DesenvolvedorCriado, resultado.AdministradorComSenhaPadrao, resultado.SemAdministrador));
        var admin = Assert.Single(Usuarios(), u => u.Nivel == NivelUsuario.Administrador);
        Assert.Equal("Manoel", admin.Nome);
        Assert.True(BCrypt.Net.BCrypt.Verify("outra-senha", admin.SenhaHash));
    }

    [Fact]
    public async Task AdministradorComASenhaDeFabrica_EAvisado()
    {
        await Garantir();

        var resultado = await Garantir();

        Assert.True(resultado.AdministradorComSenhaPadrao);
    }

    [Fact]
    public async Task JaTemAdministradorProprio_NaoCriaOutro()
    {
        using (var db = _banco.NovoContexto())
        {
            db.Usuarios.Add(new Usuario
            {
                Id = Guid.NewGuid(), Nome = "Dono", Login = "dono",
                SenhaHash = BCrypt.Net.BCrypt.HashPassword("x"),
                Nivel = NivelUsuario.Administrador, Ativo = true,
            });
            db.SaveChanges();
        }

        var resultado = await Garantir();

        Assert.False(resultado.AdministradorCriado);
        Assert.Equal("dono", Assert.Single(Usuarios(), u => u.Nivel == NivelUsuario.Administrador).Login);
    }

    [Fact]
    public async Task TodosOsAdministradoresApagados_OProximoInicioRecuperaOAcesso()
    {
        await Garantir();
        using (var db = _banco.NovoContexto())
        {
            db.Usuarios.RemoveRange(db.Usuarios.Where(u => u.Nivel == NivelUsuario.Administrador));
            db.SaveChanges();
        }

        Assert.True((await Garantir()).AdministradorCriado);
        Assert.Single(Usuarios(), u => u.Nivel == NivelUsuario.Administrador);
    }

    [Fact]
    public async Task LoginPadraoOcupadoPorOutroNivel_NaoCriaEAvisa()
    {
        using (var db = _banco.NovoContexto())
        {
            db.Usuarios.Add(new Usuario
            {
                Id = Guid.NewGuid(), Nome = "Auditor", Login = AdministradorInicial.Login,
                SenhaHash = BCrypt.Net.BCrypt.HashPassword("x"),
                Nivel = NivelUsuario.Auditor, Ativo = true,
            });
            db.SaveChanges();
        }

        var resultado = await Garantir();

        Assert.Equal((false, true), (resultado.AdministradorCriado, resultado.SemAdministrador));
        Assert.DoesNotContain(Usuarios(), u => u.Nivel == NivelUsuario.Administrador);
    }
}
