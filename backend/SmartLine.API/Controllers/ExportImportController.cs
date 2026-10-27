using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartLine.API.Autorizacao;
using SmartLine.Core.Interfaces;

namespace SmartLine.API.Controllers;

[ApiController]
[Route("api/export-import")]
[Authorize(Policy = Politicas.AdministradorOuDesenvolvedor)]
public class ExportImportController : ControllerBase
{
    private readonly IExportImportService _service;
    private readonly ILogger<ExportImportController> _logger;

    public ExportImportController(IExportImportService service, ILogger<ExportImportController> logger)
    {
        _service = service;
        _logger = logger;
    }

    private bool ChamadorDesenvolvedor => User.FindFirst("nivel")?.Value == "Desenvolvedor";

    [HttpPost("exportar")]
    public async Task<IActionResult> Exportar([FromBody] ExportOpcoes opcoes)
    {
        var zipBytes = await _service.ExportarAsync(opcoes, ChamadorDesenvolvedor);
        var nomeArquivo = $"smartline-export-{DateTime.UtcNow:yyyyMMdd-HHmmss}.zip";
        return File(zipBytes, "application/zip", nomeArquivo);
    }

    [HttpPost("previa")]
    public async Task<IActionResult> Previa(IFormFile arquivo)
    {
        using var stream = new MemoryStream();
        await arquivo.CopyToAsync(stream);
        var resumo = await _service.PreviaImportacaoAsync(stream.ToArray());
        return Ok(resumo);
    }

    [HttpPost("importar")]
    public async Task<IActionResult> Importar(IFormFile arquivo)
    {
        using var stream = new MemoryStream();
        await arquivo.CopyToAsync(stream);
        try
        {
            var resumo = await _service.ImportarAsync(stream.ToArray(), ChamadorDesenvolvedor);
            return Ok(resumo);
        }
        catch (Exception ex)
        {
            // A tela mostra o texto da resposta: melhor dizer o que travou do que um "Erro 500" seco.
            // O detalhe completo fica no log (Área do Desenvolvedor → Logs).
            _logger.LogError(ex, "Falha ao importar o pacote {Arquivo}", arquivo.FileName);
            return StatusCode(500, $"Não foi possível importar: {ex.GetBaseException().Message}");
        }
    }
}