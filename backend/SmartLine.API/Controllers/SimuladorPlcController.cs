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
/// situação, o ritmo e os valores; a medição marcada como simulada lê esse DB.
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

    /// <summary>Ligado ou desligado, e cada DB montado com o valor atual de cada linha.</summary>
    [HttpGet]
    public IActionResult Estado() => Ok(Retrato());

    /// <summary>Liga ou desliga o "PLC". Desligado, toda leitura falha (cabo solto, CPU em STOP).</summary>
    [HttpPost("ligado")]
    public IActionResult Ligar([FromBody] LigarSimuladorRequest request)
    {
        _simulador.Ligado = request.Ligado;
        return Ok(Retrato());
    }

    /// <summary>
    /// Monta o DB de uma tabela de PLC, zerado. Se o DB já existia, é refeito do zero.
    /// </summary>
    [HttpPost("dbs")]
    public async Task<IActionResult> Montar([FromBody] MontarDbSimuladoRequest request, CancellationToken cancellationToken)
    {
        var cadastro = await _tabelas.ObterAsync(request.TabelaPlcId, cancellationToken);
        if (cadastro is null)
            return BadRequest(new { mensagem = "Escolha a tabela de PLC." });

        return Alterar(() => _simulador.Montar(new TabelaPlc(
            cadastro.Nome,
            request.NumeroDb ?? cadastro.NumeroDb,
            cadastro.Linhas.Select(l => new LinhaPlc(l.Texto, l.Obrigatorio, l.Tipo, l.Endereco, l.Bit, l.Uso, l.Valor)))));
    }

    [HttpDelete("dbs/{numeroDb:int}")]
    public IActionResult Remover(int numeroDb) =>
        _simulador.Remover(numeroDb) ? Ok(Retrato()) : NotFound();

    /// <summary>Põe a máquina simulada numa situação (texto de um sinal da tabela); sem texto, nenhum sinal ligado.</summary>
    [HttpPost("dbs/{numeroDb:int}/situacao")]
    public IActionResult Situacao(int numeroDb, [FromBody] SituacaoSimuladaRequest request) =>
        Alterar(() => _simulador.DefinirSituacao(numeroDb, request.Texto));

    /// <summary>Ritmo do contador de produção enquanto rodando, em unidades do PLC por hora.</summary>
    [HttpPost("dbs/{numeroDb:int}/ritmo")]
    public IActionResult Ritmo(int numeroDb, [FromBody] RitmoSimuladoRequest request) =>
        Alterar(() => _simulador.DefinirRitmo(numeroDb, request.UnidadesPorHora));

    /// <summary>Escreve o valor de um dado (contador, velocidade, código de falha, campo extra).</summary>
    [HttpPost("dbs/{numeroDb:int}/valor")]
    public IActionResult Valor(int numeroDb, [FromBody] ValorSimuladoRequest request) =>
        Alterar(() => _simulador.DefinirValor(numeroDb, request.Texto ?? "", request.Valor));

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

    private SimuladorPlcDto Retrato()
    {
        var estado = _simulador.Estado();
        return new SimuladorPlcDto(
            estado.Ligado,
            estado.Dbs.Select(db => new DbSimuladoDto(
                db.NumeroDb,
                db.NomeTabela,
                db.Situacao,
                db.RitmoPorHora,
                db.Linhas.Select(l => new LinhaSimuladaDto(
                    l.Linha.Texto, l.Linha.Endereco, l.Linha.Tipo, l.Linha.Uso, l.Linha.Valor, PlcSimulado.EhSinal(l.Linha), l.Valor)).ToList())).ToList());
    }
}

public record LigarSimuladorRequest(bool Ligado);

/// <param name="NumeroDb">Nulo = o DB da tabela.</param>
public record MontarDbSimuladoRequest(Guid TabelaPlcId, int? NumeroDb = null);

/// <param name="Texto">Texto do sinal a ligar; nulo ou vazio = nenhum.</param>
public record SituacaoSimuladaRequest(string? Texto);

public record RitmoSimuladoRequest(double UnidadesPorHora);

public record ValorSimuladoRequest(string? Texto, double Valor);

public record SimuladorPlcDto(bool Ligado, IReadOnlyList<DbSimuladoDto> Dbs);

/// <param name="Situacao">Texto do sinal ligado; nulo = nenhum.</param>
public record DbSimuladoDto(int NumeroDb, string NomeTabela, string? Situacao, double RitmoPorHora, IReadOnlyList<LinhaSimuladaDto> Linhas);

/// <param name="Endereco">O offset byte.bit.</param>
/// <param name="ValorDoSinal">Para sinal lido de um número: o valor que o liga.</param>
/// <param name="Sinal">Liga e desliga pela situação escolhida; as outras linhas têm o valor digitado.</param>
/// <param name="ValorAtual">O que está no endereço agora.</param>
public record LinhaSimuladaDto(string Texto, string Endereco, TipoDadoPlc Tipo, UsoPlc? Uso, long? ValorDoSinal, bool Sinal, double ValorAtual);
