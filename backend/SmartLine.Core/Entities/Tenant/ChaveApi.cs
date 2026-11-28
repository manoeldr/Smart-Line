namespace SmartLine.Core.Entities.Tenant;

/// <summary>
/// Chave que uma aplicação externa (ex.: o sistema de visão) manda no cabeçalho
/// <c>X-Api-Key</c> para falar com o SmartLine. Não é de usuário e não vence como o login:
/// vale até ser revogada. O texto da chave nunca é gravado — só o hash; por isso ela é
/// mostrada uma única vez, ao ser gerada.
/// </summary>
public class ChaveApi
{
    public Guid Id { get; set; }

    /// <summary>Para quem é a chave (ex.: "Sistema de visão — Linha 1").</summary>
    public string Nome { get; set; } = string.Empty;

    /// <summary>SHA-256 da chave, em hexadecimal minúsculo. É por ele que a chave é encontrada.</summary>
    public string Hash { get; set; } = string.Empty;

    /// <summary>Últimos caracteres da chave, só para reconhecê-la na lista.</summary>
    public string Final { get; set; } = string.Empty;

    public DateTime CriadaEm { get; set; }

    /// <summary>Nulo enquanto a chave vale. Revogada não volta: gera-se outra.</summary>
    public DateTime? RevogadaEm { get; set; }

    /// <summary>Última chamada aceita com esta chave (atualizado no máximo uma vez por minuto).</summary>
    public DateTime? UltimoUsoEm { get; set; }
}
