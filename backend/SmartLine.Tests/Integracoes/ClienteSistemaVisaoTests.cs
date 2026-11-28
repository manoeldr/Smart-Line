using System.Net;
using System.Net.Http.Headers;
using SmartLine.Core.Interfaces;
using SmartLine.Integracoes.Visao;

namespace SmartLine.Tests.Integracoes;

/// <summary>As chamadas do SmartLine ao sistema de visão, com a rede trocada por respostas prontas.</summary>
public class ClienteSistemaVisaoTests
{
    private static readonly AcessoSistemaVisao Acesso = new(Guid.NewGuid(), "VISAO-01", "http://192.168.10.50:8080", "segredo");

    /// <summary>Responde no lugar da rede e anota o que foi pedido.</summary>
    private sealed class Rede(Func<string, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<(string Metodo, string Endereco, string? Chave)> Pedidos { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var chave = request.Headers.TryGetValues("X-Api-Key", out var valores) ? valores.Single() : null;
            Pedidos.Add((request.Method.Method, request.RequestUri!.ToString(), chave));
            return Task.FromResult(responder(request.RequestUri.AbsolutePath));
        }
    }

    private static HttpResponseMessage Resposta(HttpStatusCode codigo) => new(codigo);

    private static HttpResponseMessage Imagem(string tipo, params byte[] bytes)
    {
        var resposta = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };
        resposta.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(tipo);
        return resposta;
    }

    private static async Task<byte[]> Ler(Stream conteudo)
    {
        using var memoria = new MemoryStream();
        await conteudo.CopyToAsync(memoria);
        return memoria.ToArray();
    }

    // ── Zerar ───────────────────────────────────────────────────────

    [Fact]
    public async Task Zerar_ChamaOEnderecoDoContrato_ComAChave()
    {
        var rede = new Rede(_ => Resposta(HttpStatusCode.OK));
        using var cliente = new ClienteSistemaVisao(rede);

        var r = await cliente.ZerarAsync(Acesso);

        Assert.True(r.Sucesso, r.Erro);
        Assert.Equal(("POST", "http://192.168.10.50:8080/api/v1/equipamentos/VISAO-01/zerar", "segredo"), Assert.Single(rede.Pedidos));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "recusou a chave")]
    [InlineData(HttpStatusCode.NotFound, "não conhece o equipamento VISAO-01")]
    [InlineData(HttpStatusCode.InternalServerError, "respondeu com erro (500)")]
    public async Task Zerar_RespostaDeErro_ViraTextoParaATela(HttpStatusCode codigo, string erro)
    {
        using var cliente = new ClienteSistemaVisao(new Rede(_ => Resposta(codigo)));

        var r = await cliente.ZerarAsync(Acesso);

        Assert.False(r.Sucesso);
        Assert.Contains(erro, r.Erro);
    }

    [Fact]
    public async Task Zerar_SemResposta_OuSemRede_NaoZerou_ENaoTentaDeNovo()
    {
        var semResposta = new Rede(_ => throw new TaskCanceledException("tempo esgotado"));
        var semRede = new Rede(_ => throw new HttpRequestException("conexão recusada"));
        using var clienteSemResposta = new ClienteSistemaVisao(semResposta);
        using var clienteSemRede = new ClienteSistemaVisao(semRede);

        var tempo = await clienteSemResposta.ZerarAsync(Acesso);
        var rede = await clienteSemRede.ZerarAsync(Acesso);

        Assert.Contains("não respondeu em 10 segundos", tempo.Erro);
        Assert.Contains("Não foi possível falar", rede.Erro);
        Assert.Single(semResposta.Pedidos);
        Assert.Single(semRede.Pedidos);
    }

    [Fact]
    public async Task Zerar_EquipamentoSemEndereco_NemTenta()
    {
        var rede = new Rede(_ => Resposta(HttpStatusCode.OK));
        using var cliente = new ClienteSistemaVisao(rede);

        var r = await cliente.ZerarAsync(Acesso with { EnderecoSistema = null });

        Assert.Contains("não tem o endereço", r.Erro);
        Assert.Empty(rede.Pedidos);
    }

    [Fact]
    public async Task SemChaveCadastrada_OCabecalhoNaoVai()
    {
        var rede = new Rede(_ => Resposta(HttpStatusCode.OK));
        using var cliente = new ClienteSistemaVisao(rede);

        await cliente.ZerarAsync(Acesso with { ChaveSistema = null });

        Assert.Null(Assert.Single(rede.Pedidos).Chave);
    }

    // ── Câmera ──────────────────────────────────────────────────────

    [Fact]
    public async Task Camera_TemVideo_DevolveOVideoComOTipoQueVeio()
    {
        var rede = new Rede(_ => Imagem("multipart/x-mixed-replace; boundary=quadro", 1, 2, 3));
        using var cliente = new ClienteSistemaVisao(rede);

        using var fluxo = await cliente.AbrirCameraAsync(Acesso);

        Assert.NotNull(fluxo);
        Assert.True(fluxo.Video);
        Assert.Equal("multipart/x-mixed-replace; boundary=quadro", fluxo.TipoConteudo);
        Assert.Equal(new byte[] { 1, 2, 3 }, await Ler(fluxo.Conteudo));
        Assert.Equal(("GET", "http://192.168.10.50:8080/api/v1/equipamentos/VISAO-01/video", "segredo"), Assert.Single(rede.Pedidos));
    }

    [Fact]
    public async Task Camera_SemVideo_CaiParaAFoto()
    {
        var rede = new Rede(caminho => caminho.EndsWith("/imagem") ? Imagem("image/jpeg", 9) : Resposta(HttpStatusCode.NotFound));
        using var cliente = new ClienteSistemaVisao(rede);

        using var fluxo = await cliente.AbrirCameraAsync(Acesso);

        Assert.NotNull(fluxo);
        Assert.False(fluxo.Video);
        Assert.Equal("image/jpeg", fluxo.TipoConteudo);
        Assert.Equal(new[] { "/video", "/imagem" }, rede.Pedidos.Select(p => p.Endereco[p.Endereco.LastIndexOf('/')..]));
    }

    [Fact]
    public async Task Camera_ModoPedido_SoTentaAquele()
    {
        var rede = new Rede(caminho => caminho.EndsWith("/imagem") ? Imagem("image/jpeg", 9) : Resposta(HttpStatusCode.NotFound));
        using var cliente = new ClienteSistemaVisao(rede);

        using var foto = await cliente.AbrirCameraAsync(Acesso, ModoCamera.Imagem);
        using var video = await cliente.AbrirCameraAsync(Acesso, ModoCamera.Video);

        Assert.NotNull(foto);
        Assert.Null(video);
        Assert.Equal(new[] { "/imagem", "/video" }, rede.Pedidos.Select(p => p.Endereco[p.Endereco.LastIndexOf('/')..]));
    }

    [Fact]
    public async Task Camera_NadaResponde_OuSemEndereco_Nulo()
    {
        using var semRede = new ClienteSistemaVisao(new Rede(_ => throw new HttpRequestException("conexão recusada")));
        var rede = new Rede(_ => Resposta(HttpStatusCode.OK));
        using var semEndereco = new ClienteSistemaVisao(rede);

        Assert.Null(await semRede.AbrirCameraAsync(Acesso));
        Assert.Null(await semEndereco.AbrirCameraAsync(Acesso with { EnderecoSistema = null }));
        Assert.Empty(rede.Pedidos);
    }
}
