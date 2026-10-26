namespace SmartLine.Core.Licenciamento;

/// <summary>
/// Formato do MAC usado pela licença: 12 caracteres hexadecimais em maiúsculas, sem separadores.
/// É nesse formato que a chave e a senha do Desenvolvedor são derivadas, então tudo que recebe
/// MAC digitado passa por aqui antes.
/// </summary>
public static class MacAddress
{
    /// <summary>Tira separadores e espaços e sobe para maiúsculas. Não valida.</summary>
    public static string Normalizar(string? mac) =>
        new((mac ?? "").ToUpperInvariant().Where(Uri.IsHexDigit).ToArray());

    /// <summary>12 caracteres hexadecimais depois de normalizar.</summary>
    public static bool EhValido(string? mac) => Normalizar(mac).Length == 12;

    /// <summary>Para mostrar na tela: "0011223344AA" → "00-11-22-33-44-AA".</summary>
    public static string Formatar(string? mac)
    {
        var limpo = Normalizar(mac);
        return limpo.Length == 12 ? string.Join("-", Enumerable.Range(0, 6).Select(i => limpo.Substring(i * 2, 2))) : limpo;
    }
}
