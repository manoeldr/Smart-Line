namespace SmartLine.Core.Interfaces;

public interface IConfiguracaoService
{
    // Usuários
    /// <summary>
    /// Usuários. O perfil Desenvolvedor é reservado: só um Desenvolvedor vê, cria, edita, troca a senha
    /// ou desativa um usuário Desenvolvedor, e só ele dá esse nível a alguém. Um Administrador que
    /// tente recebe <see cref="PerfilReservadoException"/>.
    /// </summary>
    /// <summary>
    /// Desenvolvedor vê todos. Qualquer outro (Administrador) vê só a própria conta
    /// (<paramref name="somenteUsuario"/>): desde 23/11 gerir usuários é do Desenvolvedor.
    /// </summary>
    Task<IList<UsuarioConfDto>> GetUsuariosAsync(bool chamadorDesenvolvedor, Guid? somenteUsuario = null);
    /// <summary>Administrador editando a própria conta: só nome, login, e-mail e senha (nível, cliente e ativo ficam).</summary>
    Task<UsuarioConfDto> EditarPropriaContaAsync(Guid id, EditarUsuarioRequest req);
    Task<UsuarioConfDto> CriarUsuarioAsync(CriarUsuarioRequest req, bool chamadorDesenvolvedor);
    Task<UsuarioConfDto> EditarUsuarioAsync(Guid id, EditarUsuarioRequest req, bool chamadorDesenvolvedor);
    Task DeletarUsuarioAsync(Guid id, bool chamadorDesenvolvedor);

    // Clientes
    Task<IList<ClienteConfDto>> GetClientesAsync();
    Task<ClienteConfDto> CriarClienteAsync(CriarClienteRequest req);
    Task<ClienteConfDto> EditarClienteAsync(Guid id, EditarClienteRequest req);
    Task DeletarClienteAsync(Guid id);

    // Linhas
    Task<IList<LinhaConfDto>> GetLinhasAsync();
    Task<LinhaConfDto> CriarLinhaAsync(CriarLinhaRequest req);
    Task<LinhaConfDto> EditarLinhaAsync(Guid id, EditarLinhaRequest req);
    Task DeletarLinhaAsync(Guid id);

    // Máquinas
    Task<IList<MaquinaConfDto>> GetMaquinasAsync();
    Task<MaquinaConfDto> CriarMaquinaAsync(CriarMaquinaRequest req);
    Task<MaquinaConfDto> EditarMaquinaAsync(Guid id, EditarMaquinaRequest req);
    /// <summary>Quantidade de WISE dedicados para a máquina (1 a 4). Lança ArgumentException fora da faixa.</summary>
    Task<MaquinaConfDto> AtualizarQuantidadeWiseAsync(Guid id, int quantidade);
    Task DeletarMaquinaAsync(Guid id);

    // Campos de Máquina
    Task<IList<CampoMaquinaDto>> GetCamposMaquinaAsync(Guid maquinaId);
    Task<CampoMaquinaDto> CriarCampoMaquinaAsync(Guid maquinaId, CriarCampoMaquinaRequest req);
    Task<CampoMaquinaDto> EditarCampoMaquinaAsync(Guid id, EditarCampoMaquinaRequest req);
    Task DeletarCampoMaquinaAsync(Guid id);
}

// ── DTOs ──────────────────────────────────────────────────────
/// <summary>Tentativa de mexer no perfil Desenvolvedor sem ser Desenvolvedor.</summary>
public class PerfilReservadoException : Exception
{
    public PerfilReservadoException() : base("O perfil Desenvolvedor só pode ser alterado por um Desenvolvedor.") { }
}

/// <summary>
/// Auditor e Cliente existem para trabalhar dentro de um cliente: é o cliente deles que decide
/// quais linhas eles enxergam. Sem esse vínculo o usuário entraria sem linha nenhuma (ou, pior,
/// no último cliente que aquele computador usou).
/// </summary>
public class ClienteObrigatorioException : Exception
{
    public ClienteObrigatorioException(string nivel)
        : base($"Usuário do tipo {nivel} precisa estar ligado a um cliente.") { }
}

public record UsuarioConfDto(string Id, string Nome, string Login, string Nivel, bool Ativo, string? ClienteId, string? ClienteNome, string? Email = null);
public record ClienteConfDto(string Id, string Nome, string? Estado, bool Ativo);
// QuantidadeMaquinas: máquinas ativas da linha (só na lista; o cadastro em si devolve 0)
public record LinhaConfDto(string Id, string Nome, string ClienteId, string ClienteNome, bool Ativo, int QuantidadeMaquinas = 0);
/// <param name="QuantidadeWise">Quantidade de WISE dedicados para a máquina (1 a 4).</param>
// Descricao: a sigla da máquina (DPL, ENC…), o rótulo curto dos gráficos; obrigatória como o nome
public record MaquinaConfDto(string Id, string Nome, string? Fabricante, string? Descricao, bool Ativo, int QuantidadeWise = 1);
public record CampoMaquinaDto(string Id, string MaquinaId, string Nome, string? Unidade, int Ordem, bool Ativo);

// ── Requests ──────────────────────────────────────────────────
public record CriarUsuarioRequest(string Nome, string Login, string Senha, string Nivel, string? ClienteId, string? Email = null);
public record EditarUsuarioRequest(string Nome, string Login, string? Senha, string Nivel, bool Ativo, string? ClienteId, string? Email = null);
public record CriarClienteRequest(string Nome, string? Estado);
public record EditarClienteRequest(string Nome, string? Estado, bool Ativo);
public record CriarLinhaRequest(string Nome, string ClienteId);
public record EditarLinhaRequest(string Nome, bool Ativo);
public record CriarMaquinaRequest(string Nome, string? Fabricante, string? Descricao);
public record EditarMaquinaRequest(string Nome, string? Fabricante, string? Descricao, bool Ativo);
public record CriarCampoMaquinaRequest(string Nome, string? Unidade, int Ordem);
public record EditarCampoMaquinaRequest(string Nome, string? Unidade, int Ordem, bool Ativo);