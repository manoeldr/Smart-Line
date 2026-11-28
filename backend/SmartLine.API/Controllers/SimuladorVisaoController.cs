using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartLine.API.Autorizacao;
using SmartLine.Core.Interfaces;
using SmartLine.Integracoes.ChavesApi;
using SmartLine.Integracoes.Simulacao;

namespace SmartLine.API.Controllers;

/// <summary>
/// Área do Desenvolvedor: liga e desliga o simulador do sistema de visão. Ligado, ele manda
/// leituras pelo mesmo recebimento do sistema real e responde ao zerar e à imagem em
/// <see cref="VisaoSimuladaController"/>, por HTTP de verdade — o SmartLine fala com ele
/// exatamente como falará com o sistema de visão.
/// </summary>
[ApiController]
[Route("api/dev/simulador-visao")]
[Authorize(Policy = Politicas.Desenvolvedor)]
public class SimuladorVisaoController : ControllerBase
{
    private readonly SimuladorVisao _simulador;
    private readonly IEquipamentosVisaoService _equipamentos;

    public SimuladorVisaoController(SimuladorVisao simulador, IEquipamentosVisaoService equipamentos)
    {
        _simulador = simulador;
        _equipamentos = equipamentos;
    }

    public sealed record SimuladorVisaoDto(bool Ligado, DateTime? LigadoEm, OpcoesSimuladorVisao? Opcoes, IReadOnlyList<CameraSimuladaDto> Cameras);

    [HttpGet]
    public ActionResult<SimuladorVisaoDto> Situacao() =>
        new SimuladorVisaoDto(_simulador.Ligado, _simulador.LigadoEm, _simulador.Opcoes, _simulador.Cameras());

    /// <summary>
    /// Liga (ou religa do zero) e deixa cada câmera simulada no cadastro de equipamentos
    /// (SIM-VISAO-01…), já apontando para o simulador. Uma câmera que já estava cadastrada
    /// continua na linha e na posição em que estava; só o endereço e a chave são renovados.
    /// </summary>
    [HttpPost("ligar")]
    public async Task<ActionResult<SimuladorVisaoDto>> Ligar([FromBody] OpcoesSimuladorVisao? opcoes, CancellationToken cancellationToken)
    {
        opcoes ??= new OpcoesSimuladorVisao();
        if (SimuladorVisao.Conferir(opcoes) is { } erro)
            return BadRequest(new { mensagem = erro });

        var codigos = _simulador.Ligar(opcoes);

        // O simulador atende neste mesmo backend, pela porta em que esta chamada chegou.
        var endereco = $"http://127.0.0.1:{HttpContext.Connection.LocalPort}/{VisaoSimuladaController.Base}";
        var cadastrados = (await _equipamentos.ListarAsync(cancellationToken)).ToDictionary(e => e.Codigo);
        foreach (var codigo in codigos)
        {
            var resultado = cadastrados.TryGetValue(codigo, out var existente)
                ? await _equipamentos.EditarAsync(existente.Id,
                    new SalvarEquipamentoVisaoRequest(codigo, existente.Nome, existente.LinhaId, existente.DepoisDaMaquinaLinhaId, endereco, _simulador.Chave), cancellationToken)
                : await _equipamentos.AdicionarAsync(
                    new SalvarEquipamentoVisaoRequest(codigo, "Câmera simulada", null, null, endereco, _simulador.Chave), cancellationToken);
            if (!resultado.Sucesso)
            {
                _simulador.Desligar();
                return BadRequest(new { mensagem = $"Não foi possível cadastrar {codigo}: {resultado.Erro ?? "equipamento não encontrado"}" });
            }
        }

        return Situacao();
    }

    /// <summary>
    /// Desliga. Os equipamentos SIM-VISAO e as leituras que eles mandaram continuam no
    /// cadastro (ficam sem comunicação); para tirar, remova o equipamento.
    /// </summary>
    [HttpPost("desligar")]
    public ActionResult<SimuladorVisaoDto> Desligar()
    {
        _simulador.Desligar();
        return Situacao();
    }
}

/// <summary>
/// O sistema de visão simulado, visto de fora: os três endpoints que o contrato pede do
/// sistema de visão (zerar, vídeo e foto), atendidos pelo <see cref="SimuladorVisao"/>.
///
/// **Sem [Authorize] de propósito**: quem chama é o próprio backend, como chamaria o sistema
/// de visão, com a chave do simulador em <c>X-Api-Key</c>. Com o simulador desligado, tudo
/// aqui responde 404.
/// </summary>
[ApiController]
[Route(VisaoSimuladaController.Base + "/api/v1/equipamentos/{codigo}")]
public class VisaoSimuladaController : ControllerBase
{
    /// <summary>Onde o simulador atende; é o "endereço do sistema de visão" dos equipamentos simulados.</summary>
    public const string Base = "api/dev/visao-simulada";

    private const string Separador = "quadro";

    private readonly SimuladorVisao _simulador;
    private readonly TimeProvider _tempo;

    public VisaoSimuladaController(SimuladorVisao simulador, TimeProvider tempo)
    {
        _simulador = simulador;
        _tempo = tempo;
    }

    [HttpPost("zerar")]
    public async Task<IActionResult> Zerar(string codigo, CancellationToken cancellationToken)
    {
        if (Recusa() is { } recusa)
            return recusa;

        var camera = await _simulador.ZerarAsync(codigo, cancellationToken);
        if (camera is null)
            return NotFound();

        // O formato da resposta 200 do contrato.
        return Ok(new
        {
            equipamento = camera.Codigo,
            horario = _tempo.GetUtcNow().UtcDateTime,
            contadores = new Dictionary<string, long> { ["em_pe"] = camera.EmPe, ["tombadas"] = camera.Tombadas }
        });
    }

    [HttpGet("imagem")]
    public IActionResult Imagem(string codigo)
    {
        if (Recusa() is { } recusa)
            return recusa;
        if (!Existe(codigo))
            return NotFound();

        Response.Headers.CacheControl = "no-store";
        return File(QuadrosSimulados.Em(_tempo.GetUtcNow()), "image/jpeg");
    }

    /// <summary>MJPEG: um quadro JPEG atrás do outro, até quem está olhando fechar a conexão ou o simulador ser desligado.</summary>
    [HttpGet("video")]
    public async Task Video(string codigo, CancellationToken cancellationToken)
    {
        if (Recusa() is { } recusa)
        {
            Response.StatusCode = recusa.StatusCode;
            return;
        }
        if (!Existe(codigo))
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        Response.ContentType = $"multipart/x-mixed-replace; boundary={Separador}";
        Response.Headers.CacheControl = "no-store";
        var intervalo = TimeSpan.FromMilliseconds(1000.0 / QuadrosSimulados.QuadrosPorSegundo);
        try
        {
            while (_simulador.Ligado && !cancellationToken.IsCancellationRequested)
            {
                var quadro = QuadrosSimulados.Em(_tempo.GetUtcNow());
                var cabecalho = Encoding.ASCII.GetBytes($"--{Separador}\r\nContent-Type: image/jpeg\r\nContent-Length: {quadro.Length}\r\n\r\n");
                await Response.Body.WriteAsync(cabecalho, cancellationToken);
                await Response.Body.WriteAsync(quadro, cancellationToken);
                await Response.Body.WriteAsync("\r\n"u8.ToArray(), cancellationToken);
                await Response.Body.FlushAsync(cancellationToken);
                await Task.Delay(intervalo, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Quem estava olhando fechou.
        }
    }

    private bool Existe(string codigo) =>
        _simulador.Cameras().Any(c => string.Equals(c.Codigo, codigo, StringComparison.OrdinalIgnoreCase));

    /// <summary>404 com o simulador desligado; 401 sem a chave dele. Nulo = pode atender.</summary>
    private StatusCodeResult? Recusa()
    {
        if (_simulador.Chave is not { } chave)
            return NotFound();

        var recebida = Request.Headers[ChaveDeApi.Cabecalho].ToString();
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(recebida), Encoding.UTF8.GetBytes(chave))
            ? null
            : Unauthorized();
    }
}
