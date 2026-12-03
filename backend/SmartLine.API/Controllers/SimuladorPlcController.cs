using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartLine.API.Autorizacao;
using SmartLine.Core.Interfaces;
using SmartLine.Core.Plc;
using SmartLine.Plc.Simulacao;

namespace SmartLine.API.Controllers;

/// <summary>
/// Simulador de PLC (Área do Desenvolvedor): um PLC de mentira, em memória, para validar o Modo
/// Automático sem máquina. Monta-se um DB a partir de uma tabela de PLC e controla-se a
/// situação, o ritmo e os valores; a medição marcada como simulada lê esse DB. Pode haver vários
/// PLCs simulados ao mesmo tempo, cada um com o seu nome (que faz as vezes do IP).
/// </summary>
[ApiController]
[Route("api/dev/simulador-plc")]
[Authorize(Policy = Politicas.Desenvolvedor)]
public class SimuladorPlcController : ControllerBase
{
    private readonly PlcSimulado _simulador;
    private readonly ITabelasPlcService _tabelas;

    public SimuladorPlcController(PlcSimulado simulador, ITabelasPlcService tabelas)
    {
        _simulador = simulador;
        _tabelas = tabelas;
    }

    /// <summary>Cada PLC simulado (ligado ou não) e cada DB dele, com o valor atual de cada linha.</summary>
    [HttpGet]
    public IActionResult Estado() => Ok(Retrato());

    /// <summary>Liga ou desliga um PLC simulado. Desligado, toda leitura dele falha (cabo solto, CPU em STOP).</summary>
    [HttpPost("plcs/{plc}/ligado")]
    public IActionResult Ligar(string plc, [FromBody] LigarSimuladorRequest request) =>
        Alterar(() => _simulador.DefinirLigado(plc, request.Ligado));

    /// <summary>
    /// Monta o DB de uma tabela de PLC num PLC simulado, zerado. O PLC passa a existir com o
    /// primeiro DB; se o DB já existia, é refeito do zero.
    /// </summary>
    [HttpPost("plcs/{plc}/dbs")]
    public async Task<IActionResult> Montar(string plc, [FromBody] MontarDbSimuladoRequest request, CancellationToken cancellationToken)
    {
        var cadastro = await _tabelas.ObterAsync(request.TabelaPlcId, cancellationToken);
        if (cadastro is null)
            return BadRequest(new { mensagem = "Escolha a tabela de PLC." });

        return Alterar(() => _simulador.Montar(plc, new TabelaPlc(
            cadastro.Nome,
            request.NumeroDb ?? cadastro.NumeroDb,
            cadastro.Linhas.Select(l => new LinhaPlc(l.Texto, l.Obrigatorio, l.Tipo, l.Endereco, l.Bit, l.Uso, l.Valor)))));
    }

    /// <summary>Remove o DB. Sem DBs, o PLC simulado deixa de existir.</summary>
    [HttpDelete("plcs/{plc}/dbs/{numeroDb:int}")]
    public IActionResult Remover(string plc, int numeroDb) =>
        _simulador.Remover(plc, numeroDb) ? Ok(Retrato()) : NotFound();

    /// <summary>Põe a máquina simulada numa situação (texto de um sinal da tabela); sem texto, nenhum sinal ligado.</summary>
    [HttpPost("plcs/{plc}/dbs/{numeroDb:int}/situacao")]
    public IActionResult Situacao(string plc, int numeroDb, [FromBody] SituacaoSimuladaRequest request) =>
        Alterar(() => _simulador.DefinirSituacao(plc, numeroDb, request.Texto));

    /// <summary>Ritmo do contador de produção enquanto rodando, em unidades do PLC por hora.</summary>
    [HttpPost("plcs/{plc}/dbs/{numeroDb:int}/ritmo")]
    public IActionResult Ritmo(string plc, int numeroDb, [FromBody] RitmoSimuladoRequest request) =>
        Alterar(() => _simulador.DefinirRitmo(plc, numeroDb, request.UnidadesPorHora));

    /// <summary>
    /// Modo automático do DB: a máquina simulada alterna sozinha entre rodando e parada, sorteando
    /// a causa entre os sinais de parada da tabela. <c>ligado = false</c> desliga.
    /// </summary>
    [HttpPost("plcs/{plc}/dbs/{numeroDb:int}/automatico")]
    public IActionResult Automatico(string plc, int numeroDb, [FromBody] AutomaticoSimuladoRequest request) =>
        Alterar(() => _simulador.DefinirAutomatico(
            plc,
            numeroDb,
            request.Ligado ? new AutomaticoSimulado(request.RodandoMedioMin, request.ParadaMinimaMin, request.ParadaMaximaMin) : null));

    /// <summary>Escreve o valor de um dado (contador, velocidade, código de falha, campo extra).</summary>
    [HttpPost("plcs/{plc}/dbs/{numeroDb:int}/valor")]
    public IActionResult Valor(string plc, int numeroDb, [FromBody] ValorSimuladoRequest request) =>
        Alterar(() => _simulador.DefinirValor(plc, numeroDb, request.Texto ?? "", request.Valor));

    /// <summary>O que o simulador recusa (DB que não existe, valor que não cabe) volta como 400 com a mensagem.</summary>
    private IActionResult Alterar(Action mudanca)
    {
        try
        {
            mudanca();
            return Ok(Retrato());
        }
        catch (ArgumentException ex)
        {
            var mensagem = ex.ParamName is null ? ex.Message : ex.Message.Replace($" (Parameter '{ex.ParamName}')", "");
            return BadRequest(new { mensagem });
        }
    }

    private SimuladorPlcDto Retrato() => new(
        _simulador.Estado().Plcs.Select(plc => new ClpSimuladoDto(
            plc.Nome,
            plc.Ligado,
            plc.Dbs.Select(db => new DbSimuladoDto(
                db.NumeroDb,
                db.NomeTabela,
                db.Situacao,
                db.RitmoPorHora,
                db.Linhas.Select(l => new LinhaSimuladaDto(
                    l.Linha.Texto, l.Linha.Endereco, l.Linha.Tipo, l.Linha.Uso, l.Linha.Valor, PlcSimulado.EhSinal(l.Linha), l.Valor)).ToList(),
                db.Automatico,
                db.ProximaTrocaUtc)).ToList())).ToList());
}

public record LigarSimuladorRequest(bool Ligado);

/// <param name="NumeroDb">Nulo = o DB da tabela.</param>
public record MontarDbSimuladoRequest(Guid TabelaPlcId, int? NumeroDb = null);

/// <param name="Texto">Texto do sinal a ligar; nulo ou vazio = nenhum.</param>
public record SituacaoSimuladaRequest(string? Texto);

public record RitmoSimuladoRequest(double UnidadesPorHora);

public record ValorSimuladoRequest(string? Texto, double Valor);

/// <param name="Ligado">Falso desliga o modo automático (os tempos são ignorados).</param>
public record AutomaticoSimuladoRequest(bool Ligado, double RodandoMedioMin = 10, double ParadaMinimaMin = 1, double ParadaMaximaMin = 5);

public record SimuladorPlcDto(IReadOnlyList<ClpSimuladoDto> Plcs);

/// <param name="Nome">Faz as vezes do IP: é por ele que a medição simulada escolhe o PLC.</param>
/// <param name="Ligado">Falso = as leituras deste PLC falham.</param>
public record ClpSimuladoDto(string Nome, bool Ligado, IReadOnlyList<DbSimuladoDto> Dbs);

/// <param name="Situacao">Texto do sinal ligado; nulo = nenhum.</param>
/// <param name="Automatico">Nulo = modo automático desligado.</param>
/// <param name="ProximaTrocaUtc">No automático: quando a situação muda sozinha de novo.</param>
public record DbSimuladoDto(
    int NumeroDb,
    string NomeTabela,
    string? Situacao,
    double RitmoPorHora,
    IReadOnlyList<LinhaSimuladaDto> Linhas,
    AutomaticoSimulado? Automatico,
    DateTime? ProximaTrocaUtc);

/// <param name="Endereco">O offset byte.bit.</param>
/// <param name="ValorDoSinal">Para sinal lido de um número: o valor que o liga.</param>
/// <param name="Sinal">Liga e desliga pela situação escolhida; as outras linhas têm o valor digitado.</param>
/// <param name="ValorAtual">O que está no endereço agora.</param>
public record LinhaSimuladaDto(string Texto, string Endereco, TipoDadoPlc Tipo, UsoPlc? Uso, long? ValorDoSinal, bool Sinal, double ValorAtual);
