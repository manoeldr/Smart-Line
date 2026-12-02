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
    /// Lê o PLC uma vez com a tabela escolhida e devolve o que veio, com o texto do status.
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

        var ip = request.Simulado ? "simulador" : EnderecoRede.Normalizar(request.Ip);
        if (ip is null)
            return BadRequest(new { mensagem = "Informe o IP do PLC no formato 192.168.10.50." });
        if (request.NumeroDb < 1)
            return BadRequest(new { mensagem = "Informe o número do DB (1 ou mais)." });

        TabelaPlc tabela;
        IFontePlc fonte;
        try
        {
            tabela = new TabelaPlc(
                cadastro.Nome,
                cadastro.LeituraStatus,
                cadastro.Dados.Select(d => new PontoPlc(d.Dado, d.Tipo, d.Endereco, d.Bit)),
                cadastro.Status.Select(s => new StatusPlc(s.Valor, s.Texto, s.ContaComo)));

            var cpu = string.IsNullOrWhiteSpace(request.Cpu) ? LimitesColetaPlc.Cpus[0] : request.Cpu.Trim();
            fonte = _fabrica.Criar(new ConexaoPlc(ip, request.NumeroDb, request.Rack, request.Slot, cpu, request.Porta, request.Simulado), tabela);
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
                var status = ClassificadorStatusPlc.Classificar(tabela, amostra.Status);
                return Ok(new TesteLeituraPlcDto(
                    Sucesso: true,
                    Erro: null,
                    amostra.Status,
                    status?.Texto,
                    status?.ContaComo,
                    StatusForaDaTabela: status is null,
                    amostra.ContadorProducao,
                    amostra.ContadorRefugo,
                    amostra.CodigoFalha,
                    amostra.VelocidadeAtual,
                    amostra.VelocidadeNominal));
            }
            catch (PlcIndisponivelException ex)
            {
                _log.LogInformation("Teste de leitura do PLC {Origem} sem resposta: {Erro}", ex.Origem, ex.Message);
                return Ok(new TesteLeituraPlcDto(false, ex.Message, null, null, null, false, null, null, null, null, null));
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

/// <param name="Cpu">Nulo = S71500.</param>
/// <param name="Simulado">Usa o simulador de PLC em vez de um PLC na rede.</param>
public record TestarLeituraPlcRequest(
    Guid TabelaPlcId,
    string? Ip,
    int NumeroDb,
    int Rack = 0,
    int Slot = 1,
    string? Cpu = null,
    int Porta = 102,
    bool Simulado = false);

/// <param name="Sucesso">Falso = o PLC não respondeu; o motivo vem em <paramref name="Erro"/>.</param>
/// <param name="TextoStatus">Texto da tabela para o valor lido; nulo se o valor não está na tabela.</param>
/// <param name="ContaComo">Nulo se o valor não está na tabela ou a linha ainda está sem classificação.</param>
public record TesteLeituraPlcDto(
    bool Sucesso,
    string? Erro,
    long? ValorStatus,
    string? TextoStatus,
    ContaComoPlc? ContaComo,
    bool StatusForaDaTabela,
    long? ContadorProducao,
    long? ContadorRefugo,
    long? CodigoFalha,
    double? VelocidadeAtual,
    double? VelocidadeNominal);
