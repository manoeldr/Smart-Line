using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartLine.API.Origem;
using SmartLine.Core.Interfaces;
using System.Security.Claims;

namespace SmartLine.API.Controllers;

[ApiController]
[Route("api/sessoes")]
[Authorize]
public class SessaoController : ControllerBase
{
    private readonly ISessaoService _sessaoService;
    private readonly IGuardaDeMedicao _guarda;

    public SessaoController(ISessaoService sessaoService, IGuardaDeMedicao guarda)
    {
        _sessaoService = sessaoService;
        _guarda = guarda;
    }

    /// <summary>A medição só é operada no computador em que foi iniciada (ou no servidor).</summary>
    private ObjectResult DeOutroComputador(MedicaoDeOutroComputadorException e) =>
        StatusCode(StatusCodes.Status403Forbidden, new { mensagem = e.Message });

    [HttpPost]
    public async Task<IActionResult> Abrir([FromBody] AbrirSessaoHttpRequest request)
    {
        var usuarioId = ObterUsuarioId();
        var resultado = await _sessaoService.AbrirAsync(
            request.MaquinaLinhaId,
            usuarioId,
            new AbrirSessaoRequest(
                request.VelocidadeNominal,
                request.SobreVelocidade,
                request.PrevisaoTermino,
                request.TipoColeta,
                request.CampoMaquinaIds ?? new List<Guid>(),
                request.Inicio
            ),
            // Prende a medição a este computador (ver IGuardaDeMedicao)
            this.Origem().Computador
        );
        if (resultado is null)
            return Conflict(new { mensagem = "Já existe uma sessão ativa para esta máquina." });
        return Ok(resultado);
    }

    [HttpPatch("{id}/fechar")]
    public async Task<IActionResult> Fechar(Guid id)
    {
        try { await _guarda.GarantirPodeOperarAsync(id, this.Origem()); }
        catch (MedicaoDeOutroComputadorException e) { return DeOutroComputador(e); }

        var sucesso = await _sessaoService.FecharAsync(id);
        if (!sucesso) return NotFound();
        return NoContent();
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var sessao = await _sessaoService.GetByIdAsync(id);
        if (sessao is null) return NotFound();
        return Ok(sessao);
    }
    
    [HttpGet("ativa-do-usuario")]
    public async Task<IActionResult> GetSessaoAtivaDoUsuario()
    {
        var usuarioId = ObterUsuarioId();
        // Só devolve para o computador em que a medição foi iniciada (ou para o servidor): é o
        // que impede o mesmo login, aberto noutra estação, de continuar apontando de lá.
        var sessao = await _sessaoService.GetSessaoAtivaDoUsuarioAsync(usuarioId, this.Origem());
        if (sessao is null) return NotFound();
        return Ok(sessao);
    }
    
    [HttpPatch("{id}/estender")]
    public async Task<IActionResult> Estender(Guid id, [FromBody] EstenderSessaoRequest request)
    {
        try { await _guarda.GarantirPodeOperarAsync(id, this.Origem()); }
        catch (MedicaoDeOutroComputadorException e) { return DeOutroComputador(e); }

        var resultado = await _sessaoService.EstenderAsync(id, request.PrevisaoTermino);
        if (resultado is null) return NotFound();
        return Ok(resultado);
    }

    [HttpPatch("{id}/finalizar")]
    public async Task<IActionResult> Finalizar(Guid id, [FromBody] FinalizarSessaoHttpRequest request)
    {
        // Só o dono da sessão pode finalizar a própria medição normalmente — mas Administrador
        // e Desenvolvedor também podem finalizar sessões de qualquer usuário (ex: sessão esquecida
        // aberta por alguém que já saiu, ou finalização remota via Overview).
        var sessaoAtual = await _sessaoService.GetByIdAsync(id);
        if (sessaoAtual is null) return NotFound();

        var usuarioId = ObterUsuarioId();
        var nivel = User.FindFirst("nivel")?.Value;
        var ehDonoOuAdmin = sessaoAtual.UsuarioId == usuarioId.ToString()
            || nivel == "Administrador"
            || nivel == "Desenvolvedor";

        if (!ehDonoOuAdmin) return Forbid();

        // Administrador e Desenvolvedor finalizam de qualquer computador (é como a supervisão
        // resolve medição esquecida aberta); o dono finaliza no computador em que iniciou.
        if (nivel != "Administrador" && nivel != "Desenvolvedor")
        {
            try { await _guarda.GarantirPodeOperarAsync(id, this.Origem()); }
            catch (MedicaoDeOutroComputadorException e) { return DeOutroComputador(e); }
        }

        var sucesso = await _sessaoService.FinalizarComLeituraAsync(
            id,
            new FinalizarSessaoRequest(
                request.ProducaoFinal,
                request.RefugoFinal,
                request.Extras ?? new List<LeituraExtraFinalRequest>(),
                request.Fim
            )
        );
        if (!sucesso) return NotFound();
        return NoContent();
    }

    private Guid ObterUsuarioId()
    {
        return Guid.Parse(
            User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst("sub")?.Value
            ?? throw new Exception("Usuário não autenticado")
        );
    }
}

/// <param name="Inicio">Só a estação que começou sem servidor manda (hora real do início).</param>
public record AbrirSessaoHttpRequest(
    Guid MaquinaLinhaId,
    decimal VelocidadeNominal,
    decimal SobreVelocidade,
    DateTime? PrevisaoTermino,
    string TipoColeta,
    IList<Guid>? CampoMaquinaIds,
    DateTime? Inicio = null
);

public record EstenderSessaoRequest(DateTime PrevisaoTermino);

/// <param name="Fim">Só a estação que finalizou sem servidor manda (hora real do fim).</param>
public record FinalizarSessaoHttpRequest(
    int ProducaoFinal,
    int RefugoFinal,
    IList<LeituraExtraFinalRequest>? Extras,
    DateTime? Fim = null
);