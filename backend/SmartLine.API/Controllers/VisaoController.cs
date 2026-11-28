using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartLine.API.Autorizacao;
using SmartLine.Core.Interfaces;
using SmartLine.Integracoes.Visao;

namespace SmartLine.API.Controllers;

/// <summary>
/// O sistema de visão para quem usa o SmartLine: os contadores de cada câmera, o comando de
/// zerar e a imagem ao vivo. O cadastro fica em <see cref="IntegracoesController"/> e o que o
/// sistema de visão chama, em <see cref="IntegracaoVisaoController"/>.
/// </summary>
[ApiController]
[Route("api/visao")]
[Authorize]
public class VisaoController : ControllerBase
{
    private readonly ILeiturasVisaoService _leituras;
    private readonly IEquipamentosVisaoService _equipamentos;
    private readonly IClienteSistemaVisao _sistemaVisao;
    private readonly ILogger<VisaoController> _log;

    public VisaoController(
        ILeiturasVisaoService leituras,
        IEquipamentosVisaoService equipamentos,
        IClienteSistemaVisao sistemaVisao,
        ILogger<VisaoController> log)
    {
        _leituras = leituras;
        _equipamentos = equipamentos;
        _sistemaVisao = sistemaVisao;
        _log = log;
    }

    /// <summary>
    /// Como está cada câmera agora: contadores da última leitura, sem comunicação, quem zerou
    /// por último. De uma linha (<paramref name="linhaId"/>), na ordem em que as câmeras estão
    /// nela, ou de todas.
    /// </summary>
    [HttpGet("equipamentos")]
    public async Task<IActionResult> Equipamentos([FromQuery] Guid? linhaId, CancellationToken cancellationToken) =>
        Ok(await _leituras.SituacaoAsync(linhaId, cancellationToken));

    /// <summary>
    /// Quanto a câmera contou no período, no total e por hora (as horas vêm em UTC, só as que
    /// tiveram leitura). O período é o que a tela escolheu, de no máximo 31 dias.
    /// </summary>
    [HttpGet("equipamentos/{id:guid}/estatisticas")]
    public async Task<IActionResult> Estatisticas(Guid id, [FromQuery] DateTime inicio, [FromQuery] DateTime fim, CancellationToken cancellationToken)
    {
        var inicioUtc = inicio.ToUniversalTime();
        var fimUtc = fim.ToUniversalTime();
        if (fimUtc < inicioUtc)
            return BadRequest(new { mensagem = "O fim do período é anterior ao início." });
        if (fimUtc - inicioUtc > TimeSpan.FromDays(31))
            return BadRequest(new { mensagem = "Escolha um período de até 31 dias." });

        var estatisticas = await _leituras.EstatisticasAsync(id, inicioUtc, fimUtc, cancellationToken);
        return estatisticas is null ? NotFound() : Ok(estatisticas);
    }

    /// <summary>
    /// Botão Zerar: manda o sistema de visão zerar os contadores daquela câmera e, se ele
    /// confirmar, registra quem zerou. Se ele não responder, nada muda e a tela é avisada —
    /// não há nova tentativa automática.
    /// </summary>
    [HttpPost("equipamentos/{id:guid}/zerar")]
    [Authorize(Policy = Politicas.Operacao)]
    public async Task<IActionResult> Zerar(Guid id, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value, out var usuarioId))
            return Unauthorized();

        var acesso = await _equipamentos.ObterAcessoAsync(id, cancellationToken);
        if (acesso is null)
            return NotFound();
        if (acesso.EnderecoSistema is null)
            return BadRequest(new { mensagem = $"O equipamento {acesso.Codigo} não tem o endereço do sistema de visão cadastrado." });

        var resultado = await _sistemaVisao.ZerarAsync(acesso, cancellationToken);
        if (!resultado.Sucesso)
        {
            _log.LogWarning("Zerar {Codigo}: {Erro}", acesso.Codigo, resultado.Erro);
            return StatusCode(StatusCodes.Status502BadGateway, new { mensagem = resultado.Erro });
        }

        var zeradoEm = await _equipamentos.RegistrarZeramentoAsync(id, usuarioId, cancellationToken);
        _log.LogInformation("Contadores do equipamento de visão {Codigo} zerados pelo usuário {Usuario}.", acesso.Codigo, usuarioId);
        return Ok(new { zeradoEm });
    }

    /// <summary>
    /// A imagem da câmera, repassada do sistema de visão: a tela nunca fala direto com ele, e
    /// a chave fica só no servidor. Sem <paramref name="modo"/>, vem o vídeo (MJPEG) se o
    /// sistema de visão tiver, senão a foto do momento; <c>modo=imagem</c> pede sempre a foto
    /// e <c>modo=video</c>, sempre o vídeo. O vídeo dura enquanto a tela mantiver a chamada aberta.
    /// </summary>
    [HttpGet("equipamentos/{id:guid}/camera")]
    public async Task Camera(Guid id, [FromQuery] string? modo, CancellationToken cancellationToken)
    {
        var acesso = await _equipamentos.ObterAcessoAsync(id, cancellationToken);
        if (acesso is null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        var modoCamera = modo?.Trim().ToLowerInvariant() switch
        {
            "video" => ModoCamera.Video,
            "imagem" => ModoCamera.Imagem,
            _ => ModoCamera.Automatico
        };

        using var fluxo = await _sistemaVisao.AbrirCameraAsync(acesso, modoCamera, cancellationToken);
        if (fluxo is null)
        {
            Response.StatusCode = StatusCodes.Status502BadGateway;
            await Response.WriteAsJsonAsync(new
            {
                mensagem = acesso.EnderecoSistema is null
                    ? $"O equipamento {acesso.Codigo} não tem o endereço do sistema de visão cadastrado."
                    : "O sistema de visão não entregou a imagem da câmera."
            }, cancellationToken);
            return;
        }

        Response.ContentType = fluxo.TipoConteudo;
        Response.Headers.CacheControl = "no-store";
        Response.Headers["X-SmartLine-Camera"] = fluxo.Video ? "video" : "imagem";
        try
        {
            await fluxo.Conteudo.CopyToAsync(Response.Body, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // A tela fechou o quadro: é assim que o vídeo termina.
        }
        catch (IOException)
        {
            // O sistema de visão (ou a tela) derrubou a conexão no meio do vídeo.
        }
    }
}
