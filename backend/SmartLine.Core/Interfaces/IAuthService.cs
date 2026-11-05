namespace SmartLine.Core.Interfaces;

public interface IAuthService
{
    Task<LoginResultado?> LoginAsync(string login, string senha);

    /// <summary>
    /// "Esqueci minha senha": com o código de recuperação do dia (gerado pelo suporte para este
    /// computador e este login), grava a senha nova. Falso quando o login não existe, é
    /// Desenvolvedor (não tem senha no banco) ou o código não vale.
    /// </summary>
    Task<bool> RedefinirSenhaComCodigoAsync(string login, string codigo, string novaSenha);
}

public record LoginResultado(string Token, UsuarioDto Usuario);

public record UsuarioDto(
    string Id,
    string? ClienteId,
    string Nome,
    string Login,
    string Nivel,
    bool Ativo
);
