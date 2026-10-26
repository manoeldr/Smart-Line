namespace SmartLine.Core.Interfaces;

/// <summary>
/// O caderninho de instalações do suporte (Área do Desenvolvedor → Licença), guardado no
/// computador de quem atende: para cada computador de cliente, uma identificação e o MAC.
///
/// A chave de licença e a senha do Desenvolvedor <b>não são guardadas</b> — são derivadas do MAC
/// com o segredo da licença, então saem calculadas ao listar. Isso também significa que a lista
/// só serve em instalação da Sanmartin (mesmo segredo) e que perder o banco não perde senha
/// nenhuma: basta ter os MACs de novo.
/// </summary>
public interface IInstalacoesRegistradasService
{
    Task<IList<InstalacaoRegistradaDto>> ListarAsync(CancellationToken cancellationToken = default);

    /// <summary>Grava uma instalação (sem <paramref name="req"/>.Id, cria; com Id, atualiza).</summary>
    /// <exception cref="MacInvalidoException">MAC fora do formato.</exception>
    /// <exception cref="MacJaRegistradoException">Outra instalação já usa esse MAC.</exception>
    Task<InstalacaoRegistradaDto> SalvarAsync(SalvarInstalacaoRequest req, CancellationToken cancellationToken = default);

    Task RemoverAsync(Guid id, CancellationToken cancellationToken = default);
}

/// <param name="MacAddress">Sempre normalizado (12 hexadecimais, sem separador).</param>
/// <param name="Chave">Chave de licença daquele MAC, calculada agora.</param>
/// <param name="SenhaDesenvolvedor">Senha do login "desenvolvedor" naquele computador, calculada agora.</param>
public record InstalacaoRegistradaDto(
    string Id,
    string Identificacao,
    string MacAddress,
    string? Observacoes,
    string Chave,
    string SenhaDesenvolvedor,
    DateTime CriadoEm
);

public record SalvarInstalacaoRequest(string? Id, string Identificacao, string MacAddress, string? Observacoes);

public class MacInvalidoException : Exception
{
    public MacInvalidoException() : base("Informe o MAC com 12 caracteres hexadecimais (ex.: 00-11-22-33-44-AA).") { }
}

public class MacJaRegistradoException : Exception
{
    public MacJaRegistradoException(string identificacao)
        : base($"Esse MAC já está registrado em \"{identificacao}\".") { }
}
