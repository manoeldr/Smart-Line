using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartLine.API.Origem;
using SmartLine.Core.Interfaces;

namespace SmartLine.API.Controllers;

[ApiController]
[Route("api/leituras-extra")]
[Authorize]
public class LeituraExtraController : ControllerBase
{
    private readonly ILeituraExtraService _leituraExtraService;
    private readonly IGuardaDeMedicao _guarda;

    public LeituraExtraController(ILeituraExtraService leituraExtraService, IGuardaDeMedicao guarda)
    {
        _leituraExtraService = leituraExtraService;
        _guarda = guarda;
    }

    [HttpPost]
    public async Task<IActionResult> Registrar([FromBody] RegistrarLeituraExtraRequest request)
    {
        // A medição só é apontada no computador em que foi iniciada (ou no servidor).
        try { await _guarda.GarantirPodeOperarAsync(request.SessaoId, this.Origem()); }
        catch (MedicaoDeOutroComputadorException e) { return StatusCode(StatusCodes.Status403Forbidden, new { mensagem = e.Message }); }

        var resultado = await _leituraExtraService.RegistrarAsync(
            request.SessaoId,
            request.CampoMaquinaId,
            request.Valor,
            request.Hora
        );
        return Ok(resultado);
    }
}

public record RegistrarLeituraExtraRequest(
    Guid SessaoId,
    Guid CampoMaquinaId,
    decimal Valor,
    DateTime Hora
);
