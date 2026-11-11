using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartLine.API.Autorizacao;
using SmartLine.API.Origem;
using SmartLine.Core.Interfaces;
using SmartLine.Core.Iot;
using SmartLine.Iot.Broker;
using SmartLine.Iot.Coleta;
using SmartLine.Iot.Rede;

namespace SmartLine.API.Controllers;

/// <summary>
/// Coleta Semi Automática (WISE): ligar e desligar por máquina e acompanhar ao vivo.
/// </summary>
[ApiController]
[Route("api/coleta-iot")]
[Authorize]
public class ColetaIotController : ControllerBase
{
    private readonly IAcompanhamentoService _acompanhamentos;
    private readonly IEntradasWiseService _entradas;
    private readonly ColetaIotService _coleta;
    private readonly BrokerMqttService _broker;
    private readonly IZeradorContadoresWise _zerador;
    private readonly MonitorSinalWise _sinal;
    private readonly ILogger<ColetaIotController> _log;

    public ColetaIotController(
        IAcompanhamentoService acompanhamentos,
        IEntradasWiseService entradas,
        ColetaIotService coleta,
        BrokerMqttService broker,
        IZeradorContadoresWise zerador,
        MonitorSinalWise sinal,
        ILogger<ColetaIotController> log)
    {
        _sinal = sinal;
        _acompanhamentos = acompanhamentos;
        _entradas = entradas;
        _coleta = coleta;
        _broker = broker;
        _zerador = zerador;
        _log = log;
    }

    /// <summary>Os oito canais do WISE, para montar a tela de iniciar (o mapa é fixo).</summary>
    [HttpGet("canais")]
    public IActionResult Canais() => Ok(MapaWise.Canais.Select(c => new CanalWiseDto(
        c.Canal, c.Entrada, c.Tipo, c.Funcao, c.Descricao, c.EhContadorProducao)));

    /// <summary>Todas as coletas ligadas, com o estado ao vivo de cada máquina.</summary>
    [HttpGet]
    public async Task<IActionResult> Painel(CancellationToken cancellationToken)
    {
        var conectados = _broker.IpsConectados();
        var coletas = await _acompanhamentos.ListarEmAndamentoAsync(null, cancellationToken);
        var textos = await TextosAsync(coletas, cancellationToken);
        return Ok(coletas.Select(c => Montar(c, conectados, textos[c.MaquinaId])));
    }

    /// <summary>Coleta ligada numa máquina; 404 se a máquina não está em coleta.</summary>
    [HttpGet("maquina/{maquinaLinhaId:guid}")]
    public async Task<IActionResult> DaMaquina(Guid maquinaLinhaId, CancellationToken cancellationToken)
    {
        var coleta = (await _acompanhamentos.ListarEmAndamentoAsync(maquinaLinhaId, cancellationToken)).SingleOrDefault();
        if (coleta is null)
            return NotFound();

        var textos = await TextosAsync([coleta], cancellationToken);
        return Ok(Montar(coleta, _broker.IpsConectados(), textos[coleta.MaquinaId]));
    }

    /// <summary>
    /// Como foi a última medição IoT da máquina (WISE, entradas e multiplicadores), para o
    /// Configurar medição abrir já preenchido. 204 se a máquina nunca mediu por IoT.
    /// </summary>
    [HttpGet("maquina/{maquinaLinhaId:guid}/ultima-configuracao")]
    public async Task<IActionResult> UltimaConfiguracao(Guid maquinaLinhaId, CancellationToken cancellationToken)
    {
        var ultima = await _acompanhamentos.UltimaConfiguracaoAsync(maquinaLinhaId, cancellationToken);
        return ultima is null ? NoContent() : Ok(ultima);
    }

    /// <summary>
    /// Liga a coleta numa máquina com o WISE informado (pelo IP). Uma por
    /// chamada; várias podem rodar ao mesmo tempo. O motor começa a acompanhar
    /// em até um segundo. O WISE fica associado à máquina até finalizar.
    /// </summary>
    [HttpPost("iniciar")]
    [Authorize(Policy = Politicas.Operacao)]
    public async Task<IActionResult> Iniciar([FromBody] IniciarAcompanhamentoRequest request, CancellationToken cancellationToken)
    {
        // Sem WISE conectado a coleta começaria já sem comunicação: melhor avisar agora.
        // IP vazio ou inválido fica para o serviço, que explica o que falta.
        var wises = request.WisesDoPedido();
        var varios = wises.Count > 1;
        foreach (var wise in wises)
        {
            var ip = EnderecoRede.Normalizar(wise.EnderecoIp);
            if (ip is not null && !_broker.IpsConectados().Contains(ip))
            {
                return BadRequest(new
                {
                    mensagem = $"O WISE {ip}{(varios ? $" (WISE {wise.Numero})" : "")} não está conectado ao SmartLine. Verifique energia, rede e a " +
                               "configuração MQTT do WISE antes de iniciar (o teste de ping fica em Configuração → Dispositivos IoT)."
                });
            }
        }

        // A coleta também fica presa ao computador que a iniciou (ver IGuardaDeMedicao).
        var resultado = await _acompanhamentos.IniciarAsync(
            ObterUsuarioId(), request with { Computador = this.Origem().Computador }, cancellationToken);
        if (!resultado.Sucesso)
            return BadRequest(new { mensagem = resultado.Erro });

        // Contadores de cada WISE zerados a cada medição, para quem está em campo não precisar abrir
        // o aparelho. Se não der (porta HTTP fechada, senha trocada), a medição segue mesmo
        // assim — a produção é a diferença entre leituras, então continua certa — e a tela avisa.
        var naoZerados = new List<string>();
        foreach (var wise in wises)
        {
            var ip = EnderecoRede.Normalizar(wise.EnderecoIp)!;
            var contadores = wise.Canais
                .Select(c => c.Canal)
                .Where(c => MapaWise.Definicao(c).Tipo == TipoCanal.Contador)
                .ToList();
            var zerar = await _zerador.ZerarAsync(ip, contadores, cancellationToken);

            // O motivo técnico vai para o log (Área do Desenvolvedor); a tela recebe uma frase simples.
            if (zerar.Sucesso)
                _log.LogInformation("Contadores do WISE {EnderecoIp} zerados ao iniciar a medição: {Canais}", ip, string.Join(", ", contadores));
            else
            {
                _log.LogWarning("Não zerou os contadores do WISE {EnderecoIp} ao iniciar a medição: {Erro}", ip, zerar.Erro);
                naoZerados.Add(varios ? $"WISE {wise.Numero} ({ip})" : ip);
            }
        }

        return Ok(resultado.Iniciado! with
        {
            AvisoContadores = naoZerados.Count == 0 ? null
                : varios ? $"Não foi possível zerar os contadores de: {string.Join(", ", naoZerados)}."
                : "Não foi possível zerar os contadores do WISE."
        });
    }

    /// <summary>
    /// Finaliza a coleta gravando antes a produção pendente. Quem iniciou, ou
    /// Administrador/Desenvolvedor.
    /// </summary>
    [HttpPost("{acompanhamentoId:guid}/finalizar")]
    [Authorize(Policy = Politicas.Operacao)]
    public async Task<IActionResult> Finalizar(Guid acompanhamentoId, CancellationToken cancellationToken)
    {
        var nivel = User.FindFirst("nivel")?.Value;
        var podeFinalizarDeOutros = nivel is "Administrador" or "Desenvolvedor";

        var resultado = await _coleta.FinalizarAsync(acompanhamentoId, ObterUsuarioId(), podeFinalizarDeOutros, cancellationToken);
        return resultado switch
        {
            ResultadoFinalizacao.Finalizado => NoContent(),
            ResultadoFinalizacao.NaoEncontrado => NotFound(),
            ResultadoFinalizacao.JaFinalizado => Conflict(new { mensagem = "Esta coleta já foi finalizada." }),
            ResultadoFinalizacao.SemPermissao => StatusCode(StatusCodes.Status403Forbidden,
                new { mensagem = "Só quem iniciou a coleta, um Administrador ou um Desenvolvedor pode finalizá-la." }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    // ── Apoio ───────────────────────────────────────────────────────

    /// <summary>Textos das entradas de cada máquina do catálogo envolvida (uma consulta por tipo de máquina).</summary>
    private async Task<Dictionary<Guid, IReadOnlyDictionary<CanalWise, EntradaWiseDto>>> TextosAsync(
        IEnumerable<ColetaIotResumoDto> coletas, CancellationToken cancellationToken)
    {
        var textos = new Dictionary<Guid, IReadOnlyDictionary<CanalWise, EntradaWiseDto>>();
        foreach (var maquinaId in coletas.Select(c => c.MaquinaId).Distinct())
        {
            var entradas = await _entradas.ObterAsync(maquinaId, cancellationToken) ?? [];
            textos[maquinaId] = entradas.ToDictionary(e => e.Canal);
        }
        return textos;
    }

    private ColetaIotPainelDto Montar(
        ColetaIotResumoDto coleta,
        IReadOnlySet<string> conectados,
        IReadOnlyDictionary<CanalWise, EntradaWiseDto> textos)
    {
        // Nulo se o motor ainda não pegou esta coleta (acabou de ser iniciada).
        var situacao = _coleta.Situacao(coleta.MaquinaLinhaId);
        var aoVivo = situacao?.AcompanhamentoId == coleta.AcompanhamentoId ? situacao : null;

        // Os sensores marcados, na ordem WISE 1 → 4 e S1 → S8, só os que já mandaram valor
        var lidos = coleta.Canais.Select(c => new EntradaWise(c.Wise, c.Canal)).ToHashSet();
        IReadOnlyList<SensorAoVivoDto> sensores = aoVivo is null
            ? []
            : lidos
                .Where(e => MapaWise.Definicao(e.Canal).Tipo == TipoCanal.Estado && aoVivo.Sensores.ContainsKey(e))
                .OrderBy(e => e.Wise).ThenBy(e => e.Canal)
                .Select(e =>
                {
                    // O texto segue o sensor (ativo = 1, normal = 0); a cor segue a regra do WISE:
                    // "em falha" é estar do lado que alguma regra usa para classificar a parada.
                    var d = MapaWise.Definicao(e.Canal);
                    var bruto = aoVivo.Sensores[e];
                    var ativo = d.EstaEmAlarme(bruto);
                    var emFalha = aoVivo.SensoresEmFalha.Contains(e);
                    var texto = textos.GetValueOrDefault(e.Canal);
                    return new SensorAoVivoDto(
                        e.Canal,
                        texto?.Nome ?? d.Descricao,
                        bruto,
                        emFalha,
                        (ativo ? texto?.TextoAtivo : texto?.TextoNormal) ?? d.Descricao,
                        e.Wise);
                })
                .ToList();

        var contadores = (aoVivo?.Contadores ?? new Dictionary<EntradaWise, uint>())
            .OrderBy(c => c.Key.Wise).ThenBy(c => c.Key.Canal)
            .Select(c => new ContadorAoVivoDto(c.Key.Wise, c.Key.Canal, c.Value))
            .ToList();

        IReadOnlyList<WiseDaColetaDto> wisesDaColeta = coleta.Wises
            ?? (coleta.EnderecoIp is null ? Array.Empty<WiseDaColetaDto>() : new[] { new WiseDaColetaDto(1, coleta.EnderecoIp, null) });
        var sinais = _sinal.Sinais();
        var wises = wisesDaColeta
            .Select(w => new WiseDoPainelDto(w.Numero, w.EnderecoIp, conectados.Contains(w.EnderecoIp), aoVivo?.WisesCalados?.Contains(w.Numero) ?? false,
                sinais.GetValueOrDefault(w.EnderecoIp)?.Nivel,
                sinais.GetValueOrDefault(w.EnderecoIp) is { Erro: null, LidoEmUtc: not null }))
            .ToList();

        return new ColetaIotPainelDto(
            coleta,
            aoVivo?.Situacao,
            aoVivo?.UltimaAmostraUtc,
            coleta.ProducaoConsolidada + (aoVivo?.ProducaoPendente.Garrafas ?? 0),
            coleta.RefugoConsolidado + (aoVivo?.ProducaoPendente.Rejeito ?? 0),
            sensores,
            contadores,
            wises.Count > 0 && wises.All(w => w.Conectado),
            wises);
    }

    private Guid ObterUsuarioId() => Guid.Parse(
        User.FindFirst(ClaimTypes.NameIdentifier)?.Value
        ?? User.FindFirst("sub")?.Value
        ?? throw new InvalidOperationException("Usuário não autenticado"));
}

public record CanalWiseDto(CanalWise Canal, int Entrada, TipoCanal Tipo, FuncaoCanal Funcao, string Descricao, bool ContadorDeProducao);

/// <param name="Situacao">Nulo enquanto o motor não pegou a coleta (no primeiro segundo depois de iniciar).</param>
/// <param name="ProducaoSessao">Garrafas da sessão do dia: consolidadas + apuradas e ainda não gravadas.</param>
/// <param name="Sensores">Sensores de estado marcados na medição, com o último valor e se está em alarme.</param>
/// <param name="Contadores">Último valor bruto de cada contador, como veio do WISE (por WISE e canal).</param>
/// <param name="WiseConectado">Conexão MQTT aberta agora, em todos os WISE da coleta.</param>
/// <param name="Wises">Cada WISE da coleta: conectado agora e se está calado para o motor.</param>
public record ColetaIotPainelDto(
    ColetaIotResumoDto Coleta,
    SituacaoMaquina? Situacao,
    DateTime? UltimaMensagem,
    long ProducaoSessao,
    long RefugoSessao,
    IReadOnlyList<SensorAoVivoDto> Sensores,
    IReadOnlyList<ContadorAoVivoDto> Contadores,
    bool WiseConectado,
    IReadOnlyList<WiseDoPainelDto> Wises);

public record ContadorAoVivoDto(int Wise, CanalWise Canal, uint Valor);

/// <param name="Calado">O motor não recebe nada dele há mais que o tempo limite (a máquina fica sem comunicação).</param>
/// <param name="SinalNivel">Qualidade do sinal Wi‑Fi do WISE (0 a 5), lida do aparelho a cada minuto; nulo = ainda não lida.</param>
/// <param name="NaRede">Respondeu pela rede na última rodada do sinal: ligado, mas talvez ainda conectando no broker.</param>
public record WiseDoPainelDto(int Numero, string EnderecoIp, bool Conectado, bool Calado, int? SinalNivel = null, bool NaRede = false);

/// <param name="Nome">Nome da entrada (personalizável por máquina do catálogo).</param>
/// <param name="ValorBruto">Como veio do WISE (sensores invertidos: true = sem presença).</param>
/// <param name="Texto">O que o sensor está dizendo agora: o texto de ativo ou de normal (ex.: "Com garrafas na entrada").</param>
/// <param name="EmAlarme">Do lado da falha segundo as regras da máquina (a tela pinta). O texto segue ativo/normal.</param>
/// <param name="Wise">De qual WISE da máquina (1 com um WISE só).</param>
public record SensorAoVivoDto(CanalWise Canal, string Nome, bool ValorBruto, bool EmAlarme, string Texto, int Wise = 1);
