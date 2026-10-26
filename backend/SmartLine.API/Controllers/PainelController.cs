using Microsoft.AspNetCore.Mvc;
using SmartLine.Core.Interfaces;
using SmartLine.Iot.Coleta;

namespace SmartLine.API.Controllers;

/// <summary>
/// Painel de fábrica, para a tela que abre no navegador de qualquer computador da rede sem
/// login (uma TV no corredor, por exemplo).
///
/// **Sem [Authorize] de propósito**, e é o único endpoint assim fora da licença. Em troca é
/// fechado por construção: só GET, não aceita nenhum parâmetro (o dia é sempre hoje, pelo
/// relógio do servidor) e devolve apenas a situação de agora e os indicadores do dia. Não há
/// como pedir outro dia, outro cliente ou qualquer dado de cadastro por aqui — quem quiser
/// histórico precisa entrar no sistema. A licença continua valendo: o middleware bloqueia
/// tudo em /api numa máquina não licenciada.
/// </summary>
[ApiController]
[Route("api/painel")]
public class PainelController : ControllerBase
{
    private readonly IPainelService _painelService;
    private readonly ColetaIotService _coleta;

    public PainelController(IPainelService painelService, ColetaIotService coleta)
    {
        _painelService = painelService;
        _coleta = coleta;
    }

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var agora = DateTime.Now;
        // O dia é o de hoje no fuso deste computador, mas a janela vai em UTC: as sessões são
        // gravadas em UTC e é assim que o Dashboard recebe o período das telas.
        var inicioDoDia = agora.Date.ToUniversalTime();
        var fimDoDia = agora.Date.AddDays(1).AddTicks(-1).ToUniversalTime();
        var clientes = await _painelService.ObterAsync(inicioDoDia, fimDoDia);

        // Sem comunicação só existe em memória (motor da coleta), como no Overview.
        var comSituacaoAoVivo = clientes
            .Select(c => c with
            {
                Linhas = c.Linhas.Select(l => l with { Maquinas = l.Maquinas.Select(AoVivo).ToList() }).ToList()
            })
            .ToList();

        return Ok(new { atualizadoEm = agora, clientes = comSituacaoAoVivo });
    }

    /// <summary>
    /// Máquina em coleta Semi Automática: se o motor diz que o WISE parou de falar, a situação
    /// do painel passa a ser "sem comunicação" (o banco ainda mostra a última conhecida).
    /// </summary>
    private PainelMaquinaDto AoVivo(PainelMaquinaDto maquina)
    {
        if (maquina.AcompanhamentoId is null || !Guid.TryParse(maquina.Id, out var maquinaLinhaId))
            return maquina;

        var situacao = _coleta.Situacao(maquinaLinhaId);
        if (situacao is null || situacao.AcompanhamentoId.ToString() != maquina.AcompanhamentoId
            || situacao.Situacao != Core.Iot.SituacaoMaquina.SemComunicacao)
            return maquina;

        var minutos = situacao.UltimaAmostraUtc is { } desde
            ? (int)Math.Max(0, (DateTime.UtcNow - desde).TotalMinutes)
            : (int?)null;

        return maquina with
        {
            Situacao = nameof(Core.Iot.SituacaoMaquina.SemComunicacao),
            SemComunicacaoMinutos = minutos
        };
    }
}
