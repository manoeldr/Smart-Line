using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartLine.Core.Interfaces;
using SmartLine.Iot.Broker;
using SmartLine.Iot.Coleta;
using SmartLine.Plc.Coleta;

namespace SmartLine.API.Controllers;

[ApiController]
[Route("api/clientes")]
[Authorize]
public class ClienteController : ControllerBase
{
    private readonly IClienteService _clienteService;
    private readonly ColetaIotService _coleta;
    private readonly ColetaPlcService _coletaPlc;
    private readonly BrokerMqttService _broker;

    public ClienteController(IClienteService clienteService, ColetaIotService coleta, ColetaPlcService coletaPlc, BrokerMqttService broker)
    {
        _clienteService = clienteService;
        _coleta = coleta;
        _coletaPlc = coletaPlc;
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

    /// <summary>
    /// O que o coletor da máquina tem em memória: o do WISE (Semi Automático) ou, se a medição
    /// é pelo PLC (Automático), o do PLC. Nulo se nenhum dos dois está coletando este acompanhamento.
    /// </summary>
    private (Core.Iot.SituacaoMaquina Situacao, DateTime? UltimaLeituraUtc)? AoVivo(MaquinaLinhaOverviewDto maquina)
    {
        if (!Guid.TryParse(maquina.Id, out var maquinaLinhaId))
            return null;

        if (_coleta.Situacao(maquinaLinhaId) is { } iot && iot.AcompanhamentoId.ToString() == maquina.AcompanhamentoId)
            return (iot.Situacao, iot.UltimaAmostraUtc);
        if (_coletaPlc.SituacaoDaMaquina(maquinaLinhaId) is { } plc && plc.AcompanhamentoId.ToString() == maquina.AcompanhamentoId)
            return (plc.Situacao, plc.UltimaLeituraUtc);
        return null;
    }

    /// <summary>Situação vista pelo coletor; antes da primeira mensagem do WISE ou leitura do PLC, aguardando.</summary>
    private string SituacaoColeta(MaquinaLinhaOverviewDto maquina) =>
        (AoVivo(maquina)?.Situacao ?? Core.Iot.SituacaoMaquina.AguardandoPrimeiraAmostra).ToString();

    /// <summary>Sem comunicação: minutos desde a última mensagem do WISE ou leitura do PLC (nulo se está comunicando).</summary>
    private int? SemComunicacaoMinutos(MaquinaLinhaOverviewDto maquina)
    {
        var aoVivo = AoVivo(maquina);
        if (aoVivo is null || aoVivo.Value.Situacao != Core.Iot.SituacaoMaquina.SemComunicacao || aoVivo.Value.UltimaLeituraUtc is not { } desde)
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
