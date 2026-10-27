namespace SmartLine.Infrastructure.Atualizacao;

/// <summary>
/// De onde vêm as atualizações. Como o resto da configuração, sai das variáveis de ambiente
/// (ou do .env ao lado do .exe).
/// </summary>
public sealed class OpcoesAtualizacao
{
    public const string RepositorioPadrao = "manoeldr/smartline-atualizacoes";

    /// <summary>
    /// ATUALIZACAO_REPOSITORIO — repositório <b>público</b> onde ficam as releases com o pacote
    /// .zip, no formato "dono/repositorio". É um repositório só de pacotes: o código-fonte fica
    /// no repositório privado, e assim o download não precisa de senha nenhuma.
    /// </summary>
    public string Repositorio { get; init; } = RepositorioPadrao;

    /// <summary>ATUALIZACAO_HABILITADA — "false" desliga a verificação (cliente sem internet, ou por política).</summary>
    public bool Habilitado { get; init; } = true;

    public static OpcoesAtualizacao DoAmbiente()
    {
        var repositorio = Environment.GetEnvironmentVariable("ATUALIZACAO_REPOSITORIO")?.Trim();
        var habilitada = Environment.GetEnvironmentVariable("ATUALIZACAO_HABILITADA")?.Trim().ToLowerInvariant();

        return new OpcoesAtualizacao
        {
            Repositorio = string.IsNullOrWhiteSpace(repositorio) ? RepositorioPadrao : repositorio,
            Habilitado = habilitada is not ("false" or "0" or "nao" or "não"),
        };
    }
}
