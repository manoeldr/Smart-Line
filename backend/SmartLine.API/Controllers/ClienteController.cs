using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartLine.Core.Interfaces;
using SmartLine.Iot.Broker;
using SmartLine.Iot.Coleta;

namespace SmartLine.API.Controllers;

[ApiController]
[Route("api/clientes")]
[Authorize]
public class ClienteController : ControllerBase
{
    private readonly IClienteService _clienteService;
    private readonly ColetaIotService _coleta;
    private readonly BrokerMqttService _broker;

    public ClienteController(IClienteService clienteService, ColetaIotService coleta, BrokerMqttService broker)
    {
        _clienteService = clienteService;
        _coleta = coleta;
        _broker = broker;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var clientes = await _clienteService.GetAllAsync();
        return Ok(clientes);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var cliente = await _clienteService.GetByIdAsync(id);
        if (cliente is null) return NotFound();
        return Ok(cliente);
    }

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

    /// <summary>Dias com sessão, para marcar no calendário do filtro por data.</summary>
    [HttpGet("{id}/datas-com-sessao")]
    public async Task<IActionResult> GetDatasComSessao(Guid id, [FromQuery] Guid? linhaId) =>
        Ok(await _clienteService.GetDatasComSessaoAsync(id, linhaId));

    /// <param name="data">Filtro por data do Overview ("yyyy-MM-dd"): a sessão daquele dia em cada máquina.</param>
    [HttpGet("{id}/linhas")]
    public async Task<IActionResult> GetLinhas(Guid id, [FromQuery] string? data)
    {
        DateTime? dia = null;
        if (!string.IsNullOrWhiteSpace(data))
        {
            if (!DateTime.TryParseExact(data, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out var d))
                return BadRequest(new { mensagem = "Data inválida." });
            dia = d;
        }

        var linhas = await _clienteService.GetLinhasAsync(id, dia);
        // Dia escolhido: é a sessão daquele dia, sem a situação ao vivo.
        if (dia is not null)
            return Ok(linhas);

        var conectados = _broker.IpsConectados();

        // O que só existe em memória (motor da coleta e broker) entra aqui, sobre o que veio do banco.
        return Ok(linhas.Select(l => l with
        {
            Maquinas = l.Maquinas.Select(m => m with
            {
                SituacaoColeta = m.AcompanhamentoId is null ? null : SituacaoColeta(m),
                WiseConectado = m.EnderecoIpWise is null ? null : (m.EnderecosIpWise ?? [m.EnderecoIpWise]).All(conectados.Contains),
                SemComunicacaoMinutos = m.AcompanhamentoId is null ? null : SemComunicacaoMinutos(m)
            }).ToList()
        }));
    }
}
