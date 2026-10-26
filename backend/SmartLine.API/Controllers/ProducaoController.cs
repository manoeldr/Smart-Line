using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartLine.API.Origem;
using SmartLine.Core.Interfaces;

namespace SmartLine.API.Controllers;

[ApiController]
[Route("api/producoes")]
[Authorize]
public class ProducaoController : ControllerBase
{
    private readonly IProducaoService _producaoService;
    private readonly IGuardaDeMedicao _guarda;

    public ProducaoController(IProducaoService producaoService, IGuardaDeMedicao guarda)
    {
        _producaoService = producaoService;
        _guarda = guarda;
    }

    [HttpPost]
    public async Task<IActionResult> Registrar([FromBody] RegistrarProducaoRequest request)
    {
        // A medição só é apontada no computador em que foi iniciada (ou no servidor).
        try { await _guarda.GarantirPodeOperarAsync(request.SessaoId, this.Origem()); }
        catch (MedicaoDeOutroComputadorException e) { return StatusCode(StatusCodes.Status403Forbidden, new { mensagem = e.Message }); }

        var resultado = await _producaoService.RegistrarAsync(
            request.SessaoId,
            request.Quantidade,
            request.Refugo,
            request.Hora
        );
        return Ok(resultado);
    }
}

public record RegistrarProducaoRequest(
    Guid SessaoId,
    int Quantidade,
    int Refugo,
    DateTime Hora
);
