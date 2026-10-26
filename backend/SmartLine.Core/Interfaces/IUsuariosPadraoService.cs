namespace SmartLine.Core.Interfaces;

/// <summary>
/// Os usuários que toda instalação precisa ter, garantidos na subida do backend: o
/// <b>Administrador</b> do primeiro login (sem ele o cliente abre o sistema recém-instalado e
/// não tem como entrar) e o <b>Desenvolvedor</b> do suporte.
///
/// Idempotente: não mexe no que já existe. O Administrador só é criado quando não há nenhum —
/// instalação nova, ou banco em que todos os administradores foram apagados (é a forma de
/// recuperar o acesso sem mexer no banco).
/// </summary>
public interface IUsuariosPadraoService
{
    Task<UsuariosPadraoResultado> GarantirAsync(CancellationToken cancellationToken = default);
}

/// <param name="AdministradorCriado">Foi criado agora: o log mostra a senha inicial.</param>
/// <param name="DesenvolvedorCriado">Foi criado agora (a senha dele não fica no banco).</param>
/// <param name="AdministradorComSenhaPadrao">
/// Já existia um Administrador com a senha inicial: o backend avisa no log a cada subida, para
/// a instalação não ficar com a senha de fábrica.
/// </param>
/// <param name="SemAdministrador">
/// Não há Administrador e o login padrão está ocupado por outro usuário — caso raro, em que o
/// backend não inventa um login e só avisa.
/// </param>
public record UsuariosPadraoResultado(
    bool AdministradorCriado,
    bool DesenvolvedorCriado,
    bool AdministradorComSenhaPadrao,
    bool SemAdministrador
);

/// <summary>Credenciais iniciais do Administrador, documentadas no README e na instalação.</summary>
public static class AdministradorInicial
{
    public const string Login = "admin";
    public const string Senha = "admin123";
}
