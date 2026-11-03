using Microsoft.AspNetCore.Mvc;
using SmartLine.Core.Interfaces;
using SmartLine.Iot.Broker;
using SmartLine.Iot.Coleta;

namespace SmartLine.API.Controllers;

/// <summary>
/// Painel de fábrica, para a tela que abre no navegador de qualquer computador da rede sem
/// login (uma TV no corredor, por exemplo) — uma cópia do Overview das linhas em medição.
///
/// **Sem [Authorize] de propósito**, e é o único endpoint assim fora da licença. Em troca é
/// fechado por construção: só GET, não aceita nenhum parâmetro (o dia é sempre hoje, pelo
/// relógio do servidor) e só devolve linhas com medição em andamento. Não há como pedir outro
/// dia, outro cliente ou cadastro por aqui — quem quiser histórico precisa entrar no sistema.
/// A licença continua valendo: o middleware bloqueia tudo em /api numa máquina não licenciada.
/// </summary>
[ApiController]
[Route("api/painel")]
public class PainelController : ControllerBase
{
    private readonly IPainelService _painelService;
    private readonly ColetaIotService _coleta;
    private readonly BrokerMqttService _broker;

    public PainelController(IPainelService painelService, ColetaIotService coleta, BrokerMqttService broker)
    {
        _painelService = painelService;
        _coleta = coleta;
        _broker = broker;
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

        // Situação da coleta e WISE conectado só existem em memória (motor e broker), como no
        // Overview: é aqui que elas entram sobre o que veio do banco.
        var conectados = _broker.IpsConectados();
        var comSituacaoAoVivo = clientes
            .Select(c => c with
            {
                Linhas = c.Linhas.Select(l => l with { Linha = AoVivo(l.Linha, conectados) }).ToList()
            })
            .ToList();

        return Ok(new { atualizadoEm = agora, clientes = comSituacaoAoVivo });
    }

    private LinhaOverviewDto AoVivo(LinhaOverviewDto linha, IReadOnlySet<string> conectados) => linha with
    {
        Maquinas = linha.Maquinas.Select(m => m with
        {
            SituacaoColeta = m.AcompanhamentoId is null ? null : SituacaoColeta(m),
            WiseConectado = m.EnderecoIpWise is null ? null : (m.EnderecosIpWise ?? [m.EnderecoIpWise]).All(conectados.Contains),
            SemComunicacaoMinutos = m.AcompanhamentoId is null ? null : SemComunicacaoMinutos(m)
        }).ToList()
    };

    /// <summary>Situação vista pelo motor; antes da primeira mensagem do WISE, aguardando.</summary>
    private string SituacaoColeta(MaquinaLinhaOverviewDto maquina)
    {
        var situacao = Guid.TryParse(maquina.Id, out var maquinaLinhaId) ? _coleta.Situacao(maquinaLinhaId) : null;
        return situacao is not null && situacao.AcompanhamentoId.ToString() == maquina.AcompanhamentoId
            ? situacao.Situacao.ToString()
            : nameof(Core.Iot.SituacaoMaquina.AguardandoPrimeiraAmostra);
    }

    /// <summary>Sem comunicação: minutos desde a última mensagem do WISE (nulo se está comunicando).</summary>
    private int? SemComunicacaoMinutos(MaquinaLinhaOverviewDto maquina)
    {
        var situacao = Guid.TryParse(maquina.Id, out var maquinaLinhaId) ? _coleta.Situacao(maquinaLinhaId) : null;
        if (situacao is null || situacao.AcompanhamentoId.ToString() != maquina.AcompanhamentoId
            || situacao.Situacao != Core.Iot.SituacaoMaquina.SemComunicacao || situacao.UltimaAmostraUtc is not { } desde)
            return null;
        return (int)Math.Max(0, (DateTime.UtcNow - desde).TotalMinutes);
    }
}
