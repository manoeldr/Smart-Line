using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartLine.API.Autorizacao;
using SmartLine.Core.Interfaces;
using SmartLine.Integracoes.ChavesApi;

namespace SmartLine.API.Controllers;

/// <summary>
/// Cadastro das integrações com aplicações externas, para as telas de Configurações: as
/// chaves de API e os equipamentos (câmeras) do sistema de visão. Só Administrador e
/// Desenvolvedor. O que a aplicação externa chama fica em <see cref="IntegracaoVisaoController"/>.
/// </summary>
[ApiController]
[Route("api/integracoes")]
[Authorize(Policy = Politicas.AdministradorOuDesenvolvedor)]
public class IntegracoesController : ControllerBase
{
    private readonly IChavesApiService _chaves;
    private readonly IEquipamentosVisaoService _equipamentos;

    public IntegracoesController(IChavesApiService chaves, IEquipamentosVisaoService equipamentos)
    {
        _chaves = chaves;
        _equipamentos = equipamentos;
    }

    // ── Chaves de API ───────────────────────────────────────────────

    /// <summary>Todas as chaves, inclusive revogadas. Nunca o texto da chave: só o final.</summary>
    [HttpGet("chaves")]
    public async Task<IActionResult> ListarChaves(CancellationToken cancellationToken) =>
        Ok(await _chaves.ListarAsync(cancellationToken));

    /// <summary>
    /// Gera uma chave. **É a única vez que o texto dela aparece**: a tela mostra para copiar,
    /// e depois disso só existe o hash.
    /// </summary>
    [HttpPost("chaves")]
    public async Task<IActionResult> GerarChave([FromBody] GerarChaveApiRequest request, CancellationToken cancellationToken)
    {
        var chave = ChaveDeApi.Gerar();
        var resultado = await _chaves.RegistrarAsync(request.Nome, ChaveDeApi.Hash(chave), ChaveDeApi.Final(chave), cancellationToken);
        if (resultado.Valor is not { } registrada)
            return BadRequest(new { mensagem = resultado.Erro });

        return Ok(new ChaveApiGeradaDto(registrada.Id, registrada.Nome, registrada.Final, registrada.CriadaEm, chave));
    }

    /// <summary>Revoga: a chave para de valer na hora e não volta.</summary>
    [HttpDelete("chaves/{id:guid}")]
    public async Task<IActionResult> RevogarChave(Guid id, CancellationToken cancellationToken)
    {
        var resultado = await _chaves.RevogarAsync(id, cancellationToken);
        return resultado.NaoEncontrado ? NotFound() : NoContent();
    }

    // ── Equipamentos de visão ───────────────────────────────────────

    [HttpGet("visao/equipamentos")]
    public async Task<IActionResult> ListarEquipamentos(CancellationToken cancellationToken) =>
        Ok(await _equipamentos.ListarAsync(cancellationToken));

    [HttpPost("visao/equipamentos")]
    public async Task<IActionResult> AdicionarEquipamento([FromBody] SalvarEquipamentoVisaoRequest request, CancellationToken cancellationToken) =>
        Responder(await _equipamentos.AdicionarAsync(request, cancellationToken));

    [HttpPut("visao/equipamentos/{id:guid}")]
    public async Task<IActionResult> EditarEquipamento(Guid id, [FromBody] SalvarEquipamentoVisaoRequest request, CancellationToken cancellationToken) =>
        Responder(await _equipamentos.EditarAsync(id, request, cancellationToken));

    /// <summary>Tira do cadastro e apaga as leituras recebidas dele.</summary>
    [HttpDelete("visao/equipamentos/{id:guid}")]
    public async Task<IActionResult> RemoverEquipamento(Guid id, CancellationToken cancellationToken)
    {
        var resultado = await _equipamentos.RemoverAsync(id, cancellationToken);
        if (resultado.NaoEncontrado) return NotFound();
        if (resultado.Erro is not null) return BadRequest(new { mensagem = resultado.Erro });
        return NoContent();
    }

    private IActionResult Responder(ResultadoCadastro<EquipamentoVisaoDto> resultado)
    {
        if (resultado.NaoEncontrado) return NotFound();
        if (resultado.Erro is not null) return BadRequest(new { mensagem = resultado.Erro });
        return Ok(resultado.Valor);
    }
}

/// <param name="Nome">Para quem é a chave (ex.: "Sistema de visão — Linha 1").</param>
public record GerarChaveApiRequest(string? Nome);

/// <param name="Chave">O texto da chave. Só vem aqui, na resposta de quem gerou.</param>
public record ChaveApiGeradaDto(Guid Id, string Nome, string Final, DateTime CriadaEm, string Chave);
