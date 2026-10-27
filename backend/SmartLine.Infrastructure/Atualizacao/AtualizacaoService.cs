using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using SmartLine.Core.Interfaces;

namespace SmartLine.Infrastructure.Atualizacao;

/// <inheritdoc cref="IAtualizacaoService"/>
public class AtualizacaoService : IAtualizacaoService
{
    /// <summary>Quanto tempo a resposta do GitHub vale antes de perguntar de novo.</summary>
    private static readonly TimeSpan Validade = TimeSpan.FromHours(3);

    private readonly OpcoesAtualizacao _opcoes;
    private readonly ILogger<AtualizacaoService> _log;
    private readonly HttpClient _http;
    // Um serviço só para todo o backend (singleton): o cache vive aqui.
    private readonly SemaphoreSlim _trava = new(1, 1);
    private AtualizacaoDto? _ultima;

    public AtualizacaoService(OpcoesAtualizacao opcoes, ILogger<AtualizacaoService> log)
    {
        _opcoes = opcoes;
        _log = log;
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        // O GitHub recusa chamada sem User-Agent.
        _http.DefaultRequestHeaders.UserAgent.ParseAdd($"SmartLineScan/{VersaoInstalada}");
        _http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
    }

    public string VersaoInstalada { get; } = Formatar(Assembly.GetEntryAssembly()?.GetName().Version);

    public async Task<AtualizacaoDto> VerificarAsync(bool forcar = false, CancellationToken cancellationToken = default)
    {
        if (!_opcoes.Habilitado)
            return SemAtualizacao("A verificação de atualização está desligada neste computador.");

        await _trava.WaitAsync(cancellationToken);
        try
        {
            if (!forcar && _ultima is { ConsultadoEm: { } quando } && DateTime.UtcNow - quando < Validade)
                return _ultima;

            var resposta = await ConsultarAsync(cancellationToken);
            // Deu errado agora, mas já soubemos de uma versão antes: continua valendo a anterior.
            _ultima = resposta.Motivo is not null && _ultima is { VersaoDisponivel: not null }
                ? _ultima
                : resposta;
            return _ultima;
        }
        finally
        {
            _trava.Release();
        }
    }

    private async Task<AtualizacaoDto> ConsultarAsync(CancellationToken cancellationToken)
    {
        var endereco = $"https://api.github.com/repos/{_opcoes.Repositorio}/releases/latest";
        try
        {
            var resposta = await _http.GetAsync(endereco, cancellationToken);
            if (!resposta.IsSuccessStatusCode)
            {
                // 404 é o caso normal de "ainda não publiquei nenhuma release".
                var motivo = resposta.StatusCode == System.Net.HttpStatusCode.NotFound
                    ? $"Nenhuma versão publicada em {_opcoes.Repositorio}."
                    : $"O GitHub respondeu {(int)resposta.StatusCode}.";
                return SemAtualizacao(motivo);
            }

            var release = await resposta.Content.ReadFromJsonAsync<ReleaseGitHub>(cancellationToken);
            if (release is null) return SemAtualizacao("Resposta do GitHub em formato inesperado.");

            var disponivel = Versao(release.TagName);
            if (disponivel is null) return SemAtualizacao($"A versão publicada (\"{release.TagName}\") não está no formato 1.2.3.");

            // O pacote é o primeiro .zip anexado à release.
            var pacote = release.Assets?.FirstOrDefault(a => a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase));

            return new AtualizacaoDto(
                VersaoInstalada: VersaoInstalada,
                VersaoDisponivel: disponivel.ToString(),
                TemAtualizacao: pacote is not null && disponivel > Versao(VersaoInstalada),
                Notas: string.IsNullOrWhiteSpace(release.Body) ? null : release.Body.Trim(),
                Url: pacote?.BrowserDownloadUrl,
                TamanhoBytes: pacote?.Size,
                PublicadaEm: release.PublishedAt,
                Motivo: pacote is null ? "A versão publicada não tem o pacote .zip anexado." : null,
                ConsultadoEm: DateTime.UtcNow);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            // Sem internet é o caso comum numa fábrica: não é erro, é só não saber.
            _log.LogDebug(e, "Não foi possível consultar atualizações em {Endereco}", endereco);
            return SemAtualizacao("Sem acesso à internet para verificar atualizações.");
        }
    }

    private AtualizacaoDto SemAtualizacao(string motivo) =>
        new(VersaoInstalada, null, false, Motivo: motivo, ConsultadoEm: DateTime.UtcNow);

    /// <summary>"v1.2.3" ou "1.2.3" → Version; qualquer outra coisa → nulo.</summary>
    public static Version? Versao(string? texto)
    {
        var limpo = (texto ?? "").Trim().TrimStart('v', 'V');
        return Version.TryParse(limpo, out var versao) ? Normalizar(versao) : null;
    }

    /// <summary>Compara sempre com três partes: 1.1 e 1.1.0.0 são a mesma versão.</summary>
    private static Version Normalizar(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));

    private static string Formatar(Version? v) => v is null ? "1.0.0" : Normalizar(v).ToString();

    // ── O pedaço da resposta do GitHub que interessa ────────────────────────────────────
    private sealed record ReleaseGitHub(
        [property: JsonPropertyName("tag_name")] string TagName,
        [property: JsonPropertyName("body")] string? Body,
        [property: JsonPropertyName("published_at")] DateTime? PublishedAt,
        [property: JsonPropertyName("assets")] IList<AssetGitHub>? Assets);

    private sealed record AssetGitHub(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("size")] long Size,
        [property: JsonPropertyName("browser_download_url")] string BrowserDownloadUrl);
}
