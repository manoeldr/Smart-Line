using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartLine.API.Autorizacao;
using SmartLine.API.Origem;
using SmartLine.Core.Interfaces;
using SmartLine.Core.Iot;
using SmartLine.Core.Plc;
using SmartLine.Plc.Coleta;

namespace SmartLine.API.Controllers;

/// <summary>
/// Coleta Automática (PLC): testar a leitura, ligar e desligar por máquina e acompanhar ao vivo.
/// É o par do <see cref="ColetaIotController"/>, com as mesmas regras de quem pode o quê.
/// </summary>
[ApiController]
[Route("api/coleta-plc")]
[Authorize]
public class ColetaPlcController : ControllerBase
{
    private readonly IAcompanhamentoPlcService _acompanhamentos;
    private readonly ITabelasPlcService _tabelas;
    private readonly IFabricaFontePlc _fabrica;
    private readonly ColetaPlcService _coleta;
    private readonly ILogger<ColetaPlcController> _log;

    public ColetaPlcController(
        IAcompanhamentoPlcService acompanhamentos,
        ITabelasPlcService tabelas,
        IFabricaFontePlc fabrica,
        ColetaPlcService coleta,
        ILogger<ColetaPlcController> log)
    {
        _acompanhamentos = acompanhamentos;
        _tabelas = tabelas;
        _fabrica = fabrica;
        _coleta = coleta;
        _log = log;
    }

    /// <summary>Todas as medições automáticas que estão sendo coletadas, com o retrato ao vivo de cada uma.</summary>
    [HttpGet]
    public IActionResult Painel() => Ok(_coleta.Situacoes());

    /// <summary>
    /// Retrato ao vivo da medição automática de uma máquina. 204 se ela não está sendo coletada
    /// (sem medição, ou iniciada há instantes e o coletor ainda não pegou).
    /// </summary>
    [HttpGet("maquina/{maquinaLinhaId:guid}")]
    public IActionResult Situacao(Guid maquinaLinhaId) =>
        _coleta.SituacaoDaMaquina(maquinaLinhaId) is { } situacao ? Ok(situacao) : NoContent();

    /// <summary>
    /// Como foi a última medição automática da máquina (tabela, PLC, multiplicador e Z), para o
    /// Configurar medição abrir já preenchido. 204 se a máquina nunca mediu pelo PLC.
    /// </summary>
    [HttpGet("maquina/{maquinaLinhaId:guid}/ultima-configuracao")]
    public async Task<IActionResult> UltimaConfiguracao(Guid maquinaLinhaId, CancellationToken cancellationToken) =>
        await _acompanhamentos.UltimaConfiguracaoAsync(maquinaLinhaId, cancellationToken) is { } ultima ? Ok(ultima) : NoContent();

    /// <summary>
    /// Lê o PLC uma vez com a tabela escolhida e devolve o valor de cada linha e a situação.
    /// Serve para conferir IP, DB e tabela antes de iniciar. Não grava nada.
    ///
    /// PLC que não responde não é erro da chamada: volta 200 com <c>sucesso = false</c> e o
    /// motivo, para a tela mostrar. 400 é só para pedido incompleto (sem tabela, IP inválido).
    /// </summary>
    [HttpPost("testar-leitura")]
    [Authorize(Policy = Politicas.Operacao)]
    public async Task<IActionResult> TestarLeitura([FromBody] TestarLeituraPlcRequest request, CancellationToken cancellationToken)
    {
        var cadastro = await _tabelas.ObterAsync(request.TabelaPlcId, cancellationToken);
        if (cadastro is null)
            return BadRequest(new { mensagem = "Escolha a tabela de PLC." });

        // No simulador, o "IP" é o nome do PLC simulado.
        var ip = request.Simulado
            ? (string.IsNullOrWhiteSpace(request.Ip) ? "simulador" : request.Ip.Trim())
            : EnderecoRede.Normalizar(request.Ip);
        if (ip is null)
            return BadRequest(new { mensagem = "Informe o IP do PLC no formato 192.168.10.50." });
        if (request.NumeroDb is < 1)
            return BadRequest(new { mensagem = "Informe o número do DB (1 ou mais)." });

        TabelaPlc tabela;
        IFontePlc fonte;
        try
        {
            // O teste lê a tabela inteira, inclusive os campos opcionais e as linhas ainda sem "usar como".
            tabela = new TabelaPlc(
                cadastro.Nome,
                request.NumeroDb ?? cadastro.NumeroDb,
                cadastro.Linhas.Select(l => new LinhaPlc(l.Texto, l.Obrigatorio, l.Tipo, l.Endereco, l.Bit, l.Uso, l.Valor)));

            var cpu = string.IsNullOrWhiteSpace(request.Cpu) ? LimitesColetaPlc.Cpus[0] : request.Cpu.Trim();
            fonte = _fabrica.Criar(new ConexaoPlc(ip, tabela.NumeroDb, request.Rack, request.Slot, cpu, request.Porta, request.Simulado), tabela);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }

        await using (fonte)
        {
            try
            {
                var amostra = await fonte.LerAsync(cancellationToken);
                var linhas = tabela.Linhas
                    .Select((l, i) => new LinhaLidaPlcDto(
                        l.Texto, l.Endereco, l.Tipo, l.Uso, amostra.Valores[i], l.EhSituacao ? l.Ligado(amostra.Valores[i]) : null))
                    .ToList();
                return Ok(new TesteLeituraPlcDto(
                    Sucesso: true,
                    Erro: null,
                    amostra.Situacao?.Texto,
                    amostra.Situacao?.Uso,
                    SemSinalDeSituacao: amostra.Situacao is null,
                    linhas));
            }
            catch (PlcIndisponivelException ex)
            {
                _log.LogInformation("Teste de leitura do PLC {Origem} sem resposta: {Erro}", ex.Origem, ex.Message);
                return Ok(new TesteLeituraPlcDto(false, ex.Message, null, null, false, []));
            }
        }
    }

    /// <summary>
    /// Liga a medição automática numa máquina. O coletor começa a ler o PLC em seguida; se o
    /// PLC não responder, a medição fica "sem comunicação" até ele responder (use o testar
    /// leitura antes). A medição fica presa ao computador que a iniciou, como as outras.
    /// </summary>
    [HttpPost("iniciar")]
    [Authorize(Policy = Politicas.Operacao)]
    public async Task<IActionResult> Iniciar([FromBody] IniciarAcompanhamentoPlcRequest request, CancellationToken cancellationToken)
    {
        var resultado = await _acompanhamentos.IniciarAsync(
            ObterUsuarioId(), request with { Computador = this.Origem().Computador }, cancellationToken);
        if (!resultado.Sucesso)
            return BadRequest(new { mensagem = resultado.Erro });

        // Para a leitura começar agora, sem esperar a conferência periódica do coletor. Se
        // falhar, a medição já está gravada e o coletor a pega em poucos segundos.
        try
        {
            await _coleta.SincronizarAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.LogWarning(ex, "Medição automática {AcompanhamentoId} iniciada, mas o coletor não foi avisado na hora.", resultado.Iniciado!.AcompanhamentoId);
        }

        return Ok(resultado.Iniciado);
    }

    /// <summary>
    /// Finaliza a medição gravando antes a produção que o coletor tinha em memória. Quem
    /// iniciou, ou Administrador/Desenvolvedor.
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
            ResultadoFinalizacao.JaFinalizado => Conflict(new { mensagem = "Esta medição já foi finalizada." }),
            ResultadoFinalizacao.SemPermissao => StatusCode(StatusCodes.Status403Forbidden,
                new { mensagem = "Só quem iniciou a medição, um Administrador ou um Desenvolvedor pode finalizá-la." }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    private Guid ObterUsuarioId() => Guid.Parse(
        User.FindFirst(ClaimTypes.NameIdentifier)?.Value
        ?? User.FindFirst("sub")?.Value
        ?? throw new InvalidOperationException("Usuário não autenticado"));
}

/// <param name="NumeroDb">Nulo = o DB da tabela.</param>
/// <param name="Cpu">Nulo = S71500.</param>
/// <param name="Simulado">Usa o simulador de PLC em vez de um PLC na rede.</param>
public record TestarLeituraPlcRequest(
    Guid TabelaPlcId,
    string? Ip,
    int? NumeroDb = null,
    int Rack = 0,
    int Slot = 1,
    string? Cpu = null,
    int Porta = 102,
    bool Simulado = false);

/// <summary>O que veio do PLC para uma linha da tabela.</summary>
/// <param name="Endereco">O offset byte.bit, como na tela: "52.0", ou "20.3" num Bool.</param>
/// <param name="Valor">O que está no endereço. Bool vem 0 ou 1.</param>
/// <param name="Ligado">Só para sinal de situação: se está ligado nesta leitura. Nulo nas outras linhas.</param>
public record LinhaLidaPlcDto(string Texto, string Endereco, TipoDadoPlc Tipo, UsoPlc? Uso, double Valor, bool? Ligado);

/// <param name="Sucesso">Falso = o PLC não respondeu; o motivo vem em <paramref name="Erro"/>.</param>
/// <param name="TextoSituacao">Texto do sinal de situação ligado (o mais acima na tabela, se houver mais de um).</param>
/// <param name="UsoSituacao">Como esse sinal conta: rodando ou o tipo de parada.</param>
/// <param name="SemSinalDeSituacao">Nenhum sinal de situação ligado nesta leitura.</param>
/// <param name="Linhas">O valor lido de cada linha, na ordem da tabela.</param>
public record TesteLeituraPlcDto(
    bool Sucesso,
    string? Erro,
    string? TextoSituacao,
    UsoPlc? UsoSituacao,
    bool SemSinalDeSituacao,
    IReadOnlyList<LinhaLidaPlcDto> Linhas);
