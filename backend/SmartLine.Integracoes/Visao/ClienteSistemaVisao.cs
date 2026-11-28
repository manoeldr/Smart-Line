using System.Net;
using SmartLine.Core.Interfaces;
using SmartLine.Integracoes.ChavesApi;

namespace SmartLine.Integracoes.Visao;

/// <summary>
/// As chamadas do SmartLine até o sistema de visão — o sentido inverso do envio de leituras:
/// mandar zerar os contadores de uma câmera e buscar a imagem dela. Os caminhos são os do
/// contrato (<c>/api/v1/equipamentos/{codigo}/zerar</c>, <c>/video</c> e <c>/imagem</c>).
/// </summary>
public interface IClienteSistemaVisao
{
    /// <summary>Manda zerar todos os contadores do equipamento. Não tenta de novo sozinho.</summary>
    Task<ResultadoZerarVisao> ZerarAsync(AcessoSistemaVisao acesso, CancellationToken cancellationToken = default);

    /// <summary>
    /// Abre a imagem da câmera. Em <see cref="ModoCamera.Automatico"/> tenta o vídeo (MJPEG) e,
    /// se o sistema de visão não tiver, a foto. Nulo se nenhum dos dois respondeu.
    /// Quem chama descarta o <see cref="FluxoCamera"/> ao terminar.
    /// </summary>
    Task<FluxoCamera?> AbrirCameraAsync(AcessoSistemaVisao acesso, ModoCamera modo = ModoCamera.Automatico, CancellationToken cancellationToken = default);
}

public enum ModoCamera
{
    /// <summary>Vídeo se houver; senão, foto.</summary>
    Automatico,

    /// <summary>Só o vídeo (MJPEG, <c>multipart/x-mixed-replace</c>).</summary>
    Video,

    /// <summary>Só a foto do momento (JPEG).</summary>
    Imagem
}

/// <param name="Erro">Texto para a tela; nulo quando zerou.</param>
public sealed record ResultadoZerarVisao(bool Sucesso, string? Erro)
{
    public static ResultadoZerarVisao Ok { get; } = new(true, null);
    public static ResultadoZerarVisao Falha(string erro) => new(false, erro);
}

/// <summary>
/// A resposta do sistema de visão ainda aberta, para ser repassada à tela enquanto ela
/// estiver olhando (o vídeo não tem fim). Descartar fecha a conexão com o sistema de visão.
/// </summary>
public sealed class FluxoCamera : IDisposable
{
    private readonly HttpResponseMessage _resposta;

    public FluxoCamera(HttpResponseMessage resposta, Stream conteudo, bool video)
    {
        _resposta = resposta;
        Conteudo = conteudo;
        Video = video;
        TipoConteudo = resposta.Content.Headers.ContentType?.ToString() ?? "image/jpeg";
    }

    public Stream Conteudo { get; }

    /// <summary>Como veio do sistema de visão (no vídeo, traz o separador dos quadros).</summary>
    public string TipoConteudo { get; }

    /// <summary>Verdadeiro = vídeo contínuo; falso = uma foto só.</summary>
    public bool Video { get; }

    public void Dispose() => _resposta.Dispose();
}

public sealed class ClienteSistemaVisao : IClienteSistemaVisao, IDisposable
{
    /// <summary>Do contrato: sem resposta em 10 segundos, o SmartLine avisa que não zerou.</summary>
    public static readonly TimeSpan TempoLimite = TimeSpan.FromSeconds(10);

    private readonly HttpClient _http;

    public ClienteSistemaVisao()
        // O sistema de visão está na rede da planta: nunca passar pelo proxy do Windows (um
        // proxy corporativo responde 400 para IPs internos que não conhece), como no WISE.
        : this(new HttpClientHandler { UseProxy = false })
    {
    }

    /// <summary>Para os testes: responde no lugar da rede.</summary>
    public ClienteSistemaVisao(HttpMessageHandler rede)
    {
        // No vídeo o tempo limite vale só até a resposta começar (os cabeçalhos): depois disso
        // a conexão fica aberta enquanto a tela estiver olhando.
        _http = new HttpClient(rede) { Timeout = TempoLimite };
    }

    /// <summary>Endereço de uma operação do equipamento no sistema de visão.</summary>
    public static string Caminho(AcessoSistemaVisao acesso, string operacao) =>
        $"{acesso.EnderecoSistema!.TrimEnd('/')}/api/v1/equipamentos/{Uri.EscapeDataString(acesso.Codigo)}/{operacao}";

    public async Task<ResultadoZerarVisao> ZerarAsync(AcessoSistemaVisao acesso, CancellationToken cancellationToken = default)
    {
        if (acesso.EnderecoSistema is null)
            return ResultadoZerarVisao.Falha($"O equipamento {acesso.Codigo} não tem o endereço do sistema de visão cadastrado.");

        try
        {
            using var pedido = Pedido(HttpMethod.Post, acesso, "zerar");
            using var resposta = await _http.SendAsync(pedido, cancellationToken);
            return resposta.StatusCode switch
            {
                HttpStatusCode.OK => ResultadoZerarVisao.Ok,
                HttpStatusCode.Unauthorized => ResultadoZerarVisao.Falha("O sistema de visão recusou a chave cadastrada. Confira a chave do equipamento."),
                HttpStatusCode.NotFound => ResultadoZerarVisao.Falha($"O sistema de visão não conhece o equipamento {acesso.Codigo}."),
                _ => ResultadoZerarVisao.Falha($"O sistema de visão respondeu com erro ({(int)resposta.StatusCode}). Os contadores não foram zerados.")
            };
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ResultadoZerarVisao.Falha($"O sistema de visão não respondeu em {TempoLimite.TotalSeconds:0} segundos. Os contadores não foram zerados.");
        }
        catch (HttpRequestException)
        {
            return ResultadoZerarVisao.Falha("Não foi possível falar com o sistema de visão. Os contadores não foram zerados.");
        }
    }

    public async Task<FluxoCamera?> AbrirCameraAsync(
        AcessoSistemaVisao acesso,
        ModoCamera modo = ModoCamera.Automatico,
        CancellationToken cancellationToken = default)
    {
        if (acesso.EnderecoSistema is null)
            return null;

        if (modo != ModoCamera.Imagem && await AbrirAsync(acesso, "video", video: true, cancellationToken) is { } video)
            return video;
        if (modo != ModoCamera.Video && await AbrirAsync(acesso, "imagem", video: false, cancellationToken) is { } imagem)
            return imagem;
        return null;
    }

    private async Task<FluxoCamera?> AbrirAsync(AcessoSistemaVisao acesso, string operacao, bool video, CancellationToken cancellationToken)
    {
        HttpResponseMessage? resposta = null;
        try
        {
            using var pedido = Pedido(HttpMethod.Get, acesso, operacao);
            resposta = await _http.SendAsync(pedido, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!resposta.IsSuccessStatusCode)
            {
                resposta.Dispose();
                return null;
            }

            return new FluxoCamera(resposta, await resposta.Content.ReadAsStreamAsync(cancellationToken), video);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            resposta?.Dispose();
            return null;
        }
        catch (HttpRequestException)
        {
            resposta?.Dispose();
            return null;
        }
    }

    private static HttpRequestMessage Pedido(HttpMethod metodo, AcessoSistemaVisao acesso, string operacao)
    {
        var pedido = new HttpRequestMessage(metodo, Caminho(acesso, operacao));
        if (!string.IsNullOrEmpty(acesso.ChaveSistema))
            pedido.Headers.TryAddWithoutValidation(ChaveDeApi.Cabecalho, acesso.ChaveSistema);
        return pedido;
    }

    public void Dispose() => _http.Dispose();
}
