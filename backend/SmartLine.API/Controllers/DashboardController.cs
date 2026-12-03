using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartLine.Core.Interfaces;
using SmartLine.Iot.Coleta;
using SmartLine.Plc.Coleta;

namespace SmartLine.API.Controllers;

[ApiController]
[Route("api/dashboard")]
[Authorize]
public class DashboardController : ControllerBase
{
    private readonly IDashboardService _dashboardService;
    private readonly ColetaIotService _coleta;
    private readonly ColetaPlcService _coletaPlc;

    public DashboardController(IDashboardService dashboardService, ColetaIotService coleta, ColetaPlcService coletaPlc)
    {
        _dashboardService = dashboardService;
        _coleta = coleta;
        _coletaPlc = coletaPlc;
    }

    [HttpGet("linhas/{linhaId}")]
    public async Task<IActionResult> GetDashboardLinha(Guid linhaId, [FromQuery] DateTime inicio, [FromQuery] DateTime fim)
    {
        var resultado = await _dashboardService.GetDashboardLinhaAsync(linhaId, inicio, fim);

        // Semi Automático e Automático: a situação ao vivo é a do coletor (só existe em memória).
        return Ok(resultado.Select(m => m.AcompanhamentoId is null ? m : m with { SituacaoAoVivo = SituacaoColeta(m) }));
    }

    /// <summary>Visão da linha inteira: OEE pela máquina crítica e paradas somadas de todas as máquinas.</summary>
    [HttpGet("linhas/{linhaId}/geral")]
    public async Task<IActionResult> GetLinhaGeral(Guid linhaId, [FromQuery] DateTime inicio, [FromQuery] DateTime fim) =>
        Ok(await _dashboardService.GetLinhaGeralAsync(linhaId, inicio, fim));

    /// <summary>
    /// Situação vista pelo coletor da máquina — o do WISE ou, na medição pelo PLC, o do PLC.
    /// Antes da primeira mensagem ou leitura, aguardando.
    /// </summary>
    private string SituacaoColeta(MaquinaDashboardDto maquina)
    {
        var aguardando = nameof(Core.Iot.SituacaoMaquina.AguardandoPrimeiraAmostra);
        if (!Guid.TryParse(maquina.MaquinaLinhaId, out var maquinaLinhaId))
            return aguardando;

        if (_coleta.Situacao(maquinaLinhaId) is { } iot && iot.AcompanhamentoId.ToString() == maquina.AcompanhamentoId)
            return iot.Situacao.ToString();
        if (_coletaPlc.SituacaoDaMaquina(maquinaLinhaId) is { } plc && plc.AcompanhamentoId.ToString() == maquina.AcompanhamentoId)
            return plc.Situacao.ToString();
        return aguardando;
    }
}
