namespace SmartLine.Core.Interfaces;

/// <summary>
/// Chaves de API das aplicações externas. Quem gera a chave e calcula o hash é a camada de
/// integração (<c>SmartLine.Integracoes</c>); aqui só entra o hash — o texto da chave nunca
/// chega ao banco.
/// </summary>
public interface IChavesApiService
{
    /// <summary>Todas, inclusive as revogadas, da mais nova para a mais antiga.</summary>
    Task<IReadOnlyList<ChaveApiDto>> ListarAsync(CancellationToken cancellationToken = default);

    /// <summary>Guarda uma chave recém-gerada. Recusa nome vazio ou longo demais.</summary>
    Task<ResultadoCadastro<ChaveApiDto>> RegistrarAsync(string? nome, string hash, string final, CancellationToken cancellationToken = default);

    /// <summary>Revoga. Revogar de novo não é erro; a chave não volta a valer.</summary>
    Task<ResultadoCadastro<bool>> RevogarAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Verdadeiro se existe chave com esse hash e ela não foi revogada. Marca o último uso.</summary>
    Task<bool> EstaAtivaAsync(string hash, CancellationToken cancellationToken = default);
}

/// <param name="Final">Últimos caracteres da chave, para reconhecê-la na lista.</param>
public record ChaveApiDto(Guid Id, string Nome, string Final, DateTime CriadaEm, DateTime? RevogadaEm, DateTime? UltimoUsoEm);

/// <summary>Limites do cadastro de chaves de API.</summary>
public static class LimitesChaveApi
{
    public const int TamanhoMaximoNome = 60;
}
