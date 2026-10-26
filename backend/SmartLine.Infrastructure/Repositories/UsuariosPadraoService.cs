using Microsoft.EntityFrameworkCore;
using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Enums;
using SmartLine.Core.Interfaces;
using SmartLine.Infrastructure.Data;

namespace SmartLine.Infrastructure.Repositories;

/// <inheritdoc cref="IUsuariosPadraoService"/>
public class UsuariosPadraoService : IUsuariosPadraoService
{
    private readonly SmartLineDbContext _context;

    public UsuariosPadraoService(SmartLineDbContext context)
    {
        _context = context;
    }

    public async Task<UsuariosPadraoResultado> GarantirAsync(CancellationToken cancellationToken = default)
    {
        var administradores = await _context.Usuarios
            .Where(u => u.Nivel == NivelUsuario.Administrador)
            .ToListAsync(cancellationToken);

        var criouAdministrador = false;
        var semAdministrador = false;
        var senhaPadrao = false;

        if (administradores.Count == 0)
        {
            // O login padrão pode já estar em uso por um usuário de outro nível. Nesse caso o
            // backend não inventa um login parecido: quem instalou resolve (o Desenvolvedor
            // entra e cria o Administrador).
            var loginOcupado = await _context.Usuarios
                .AnyAsync(u => u.Login == AdministradorInicial.Login, cancellationToken);

            if (loginOcupado)
            {
                semAdministrador = true;
            }
            else
            {
                _context.Usuarios.Add(new Usuario
                {
                    Id = Guid.NewGuid(),
                    Nome = "Administrador",
                    Login = AdministradorInicial.Login,
                    SenhaHash = BCrypt.Net.BCrypt.HashPassword(AdministradorInicial.Senha),
                    Nivel = NivelUsuario.Administrador,
                    Ativo = true,
                    CriadoEm = DateTime.UtcNow,
                });
                criouAdministrador = true;
            }
        }
        else
        {
            // Instalação que ficou com a senha de fábrica: vale um aviso em cada subida.
            senhaPadrao = administradores.Any(u => Confere(AdministradorInicial.Senha, u.SenhaHash));
        }

        // A senha do Desenvolvedor não fica no banco: é derivada do segredo da licença e do MAC
        // deste computador (ILicencaService.GerarSenhaDesenvolvedor), então nem o Administrador
        // nem quem edita o banco consegue trocá-la.
        var criouDesenvolvedor = false;
        if (!await _context.Usuarios.AnyAsync(u => u.Nivel == NivelUsuario.Desenvolvedor, cancellationToken))
        {
            _context.Usuarios.Add(new Usuario
            {
                Id = Guid.NewGuid(),
                Nome = "Desenvolvedor",
                Login = "desenvolvedor",
                SenhaHash = "(senha derivada do segredo; não fica no banco)",
                Nivel = NivelUsuario.Desenvolvedor,
                Ativo = true,
                CriadoEm = DateTime.UtcNow,
            });
            criouDesenvolvedor = true;
        }

        if (criouAdministrador || criouDesenvolvedor)
            await _context.SaveChangesAsync(cancellationToken);

        return new UsuariosPadraoResultado(criouAdministrador, criouDesenvolvedor, senhaPadrao, semAdministrador);
    }

    /// <summary>O hash do banco é da senha informada? Hash inválido (ou vazio) só devolve falso.</summary>
    private static bool Confere(string senha, string hash)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(senha, hash);
        }
        catch
        {
            return false;
        }
    }
}
