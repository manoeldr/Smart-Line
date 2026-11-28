using System.Security.Cryptography;
using System.Text;

namespace SmartLine.Integracoes.ChavesApi;

/// <summary>
/// A chave que uma aplicação externa manda em toda chamada. É gerada aqui, mostrada uma
/// única vez a quem a gerou e guardada só como hash — quem ler o banco não consegue usá-la.
/// </summary>
public static class ChaveDeApi
{
    /// <summary>Cabeçalho HTTP em que a chave vem.</summary>
    public const string Cabecalho = "X-Api-Key";

    /// <summary>Toda chave do SmartLine começa assim, para ser reconhecida num arquivo de configuração.</summary>
    public const string Prefixo = "sls_";

    /// <summary>Chave nova: o prefixo e 48 caracteres hexadecimais (192 bits aleatórios).</summary>
    public static string Gerar() =>
        Prefixo + Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();

    /// <summary>
    /// SHA-256 da chave, em hexadecimal minúsculo. Hash simples (sem sal nem custo) basta
    /// porque a chave é aleatória e longa: não há o que adivinhar, ao contrário de uma senha.
    /// </summary>
    public static string Hash(string chave) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(chave.Trim()))).ToLowerInvariant();

    /// <summary>Os últimos 4 caracteres, para reconhecer a chave na lista sem revelá-la.</summary>
    public static string Final(string chave) => chave.Length <= 4 ? chave : chave[^4..];
}
