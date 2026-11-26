using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartLine.API.Autorizacao;
using SmartLine.Core.Interfaces;

namespace SmartLine.API.Controllers;

[ApiController]
[Route("api/configuracao")]
[Authorize]
public class ConfiguracaoController : ControllerBase
{
    private readonly IConfiguracaoService _service;
    private readonly IMaquinaService _maquinas;

    public ConfiguracaoController(IConfiguracaoService service, IMaquinaService maquinas)
    {
        _service = service;
        _maquinas = maquinas;
    }

    // ── Motivos de paradas planejadas (aba Geral) ──────────────
    // Uma lista só para a instalação: almoço, setup, troca de turno… Quem edita é
    // Administrador/Desenvolvedor; a tela de Medição continua podendo acrescentar um na hora.

    [HttpGet("motivos-planejados")]
    public async Task<IActionResult> MotivosPlanejados() => Ok(await _maquinas.ListarPlanejadosAsync());

    [HttpPost("motivos-planejados")]
    [Authorize(Policy = Politicas.AdministradorOuDesenvolvedor)]
    public async Task<IActionResult> CriarMotivoPlanejado([FromBody] MotivoPlanejadoRequest req)
    {
        try { return Ok(await _maquinas.CriarMotivoParadaPlanejadoAsync(req.Nome)); }
        catch (ArgumentException ex) { return BadRequest(new { mensagem = ex.Message }); }
    }

    [HttpPut("motivos-planejados/{id}")]
    [Authorize(Policy = Politicas.AdministradorOuDesenvolvedor)]
    public async Task<IActionResult> RenomearMotivoPlanejado(Guid id, [FromBody] MotivoPlanejadoRequest req)
    {
        try
        {
            var motivo = await _maquinas.RenomearPlanejadoAsync(id, req.Nome);
            return motivo is null ? NotFound() : Ok(motivo);
        }
        catch (ArgumentException ex) { return BadRequest(new { mensagem = ex.Message }); }
    }

    /// <summary>Tira o motivo da lista; as paradas já registradas com ele continuam mostrando o nome.</summary>
    [HttpDelete("motivos-planejados/{id}")]
    [Authorize(Policy = Politicas.AdministradorOuDesenvolvedor)]
    public async Task<IActionResult> RemoverMotivoPlanejado(Guid id) =>
        await _maquinas.DeletarMotivoParadaAsync(id) ? NoContent() : NotFound();

    // ── Usuários ──────────────────────────────────────────────
    // Desde 23/11 gerir usuários (criar, mudar nível, ativar/desativar, remover) é só do
    // Desenvolvedor. O Administrador vê e edita só a própria conta (nome, login, e-mail, senha).
    // O perfil Desenvolvedor continua reservado (ver IConfiguracaoService); recusa = 403 com mensagem.
    private bool ChamadorDesenvolvedor => User.FindFirst("nivel")?.Value == "Desenvolvedor";

    private Guid ChamadorId => Guid.Parse(
        User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
        ?? User.FindFirst("sub")?.Value
        ?? throw new InvalidOperationException("Usuário não autenticado"));

    private ObjectResult Reservado(PerfilReservadoException e) =>
        StatusCode(StatusCodes.Status403Forbidden, new { mensagem = e.Message });

    [HttpGet("usuarios")]
    [Authorize(Policy = Politicas.AdministradorOuDesenvolvedor)]
    public async Task<IActionResult> GetUsuarios() =>
        Ok(await _service.GetUsuariosAsync(ChamadorDesenvolvedor, ChamadorDesenvolvedor ? null : ChamadorId));

    [HttpPost("usuarios")]
    [Authorize(Policy = Politicas.Desenvolvedor)]
    public async Task<IActionResult> CriarUsuario([FromBody] CriarUsuarioRequest req)
    {
        try { return Ok(await _service.CriarUsuarioAsync(req, ChamadorDesenvolvedor)); }
        catch (PerfilReservadoException e) { return Reservado(e); }
        catch (ClienteObrigatorioException e) { return BadRequest(new { mensagem = e.Message }); }
    }

    [HttpPut("usuarios/{id}")]
    [Authorize(Policy = Politicas.AdministradorOuDesenvolvedor)]
    public async Task<IActionResult> EditarUsuario(Guid id, [FromBody] EditarUsuarioRequest req)
    {
        try
        {
            if (ChamadorDesenvolvedor)
                return Ok(await _service.EditarUsuarioAsync(id, req, true));
            if (id != ChamadorId)
                return StatusCode(StatusCodes.Status403Forbidden, new { mensagem = "Só o Desenvolvedor altera outros usuários." });
            return Ok(await _service.EditarPropriaContaAsync(id, req));
        }
        catch (PerfilReservadoException e) { return Reservado(e); }
        catch (ClienteObrigatorioException e) { return BadRequest(new { mensagem = e.Message }); }
    }

    [HttpDelete("usuarios/{id}")]
    [Authorize(Policy = Politicas.Desenvolvedor)]
    public async Task<IActionResult> DeletarUsuario(Guid id)
    {
        try { await _service.DeletarUsuarioAsync(id, ChamadorDesenvolvedor); }
        catch (PerfilReservadoException e) { return Reservado(e); }
        return NoContent();
    }

    // ── Clientes ──────────────────────────────────────────────
    [HttpGet("clientes")]
    public async Task<IActionResult> GetClientes() =>
        Ok(await _service.GetClientesAsync());

    [HttpPost("clientes")]
    public async Task<IActionResult> CriarCliente([FromBody] CriarClienteRequest req) =>
        Ok(await _service.CriarClienteAsync(req));

    [HttpPut("clientes/{id}")]
    public async Task<IActionResult> EditarCliente(Guid id, [FromBody] EditarClienteRequest req) =>
        Ok(await _service.EditarClienteAsync(id, req));

    [HttpDelete("clientes/{id}")]
    public async Task<IActionResult> DeletarCliente(Guid id)
    {
        await _service.DeletarClienteAsync(id);
        return NoContent();
    }

    // ── Linhas ────────────────────────────────────────────────
    [HttpGet("linhas")]
    public async Task<IActionResult> GetLinhas() =>
        Ok(await _service.GetLinhasAsync());

    [HttpPost("linhas")]
    public async Task<IActionResult> CriarLinha([FromBody] CriarLinhaRequest req) =>
        Ok(await _service.CriarLinhaAsync(req));

    [HttpPut("linhas/{id}")]
    public async Task<IActionResult> EditarLinha(Guid id, [FromBody] EditarLinhaRequest req) =>
        Ok(await _service.EditarLinhaAsync(id, req));

    [HttpDelete("linhas/{id}")]
    public async Task<IActionResult> DeletarLinha(Guid id)
    {
        await _service.DeletarLinhaAsync(id);
        return NoContent();
    }

    // ── Máquinas ──────────────────────────────────────────────
    [HttpGet("maquinas")]
    public async Task<IActionResult> GetMaquinas() =>
        Ok(await _service.GetMaquinasAsync());

    [HttpPost("maquinas")]
    public async Task<IActionResult> CriarMaquina([FromBody] CriarMaquinaRequest req)
    {
        try { return Ok(await _service.CriarMaquinaAsync(req)); }
        catch (ArgumentException ex) { return BadRequest(new { mensagem = ex.Message }); }
    }

    [HttpPut("maquinas/{id}")]
    public async Task<IActionResult> EditarMaquina(Guid id, [FromBody] EditarMaquinaRequest req)
    {
        try { return Ok(await _service.EditarMaquinaAsync(id, req)); }
        catch (ArgumentException ex) { return BadRequest(new { mensagem = ex.Message }); }
    }

    /// <summary>Quantidade de WISE dedicados para a máquina (aba IoT da máquina).</summary>
    [HttpPut("maquinas/{id}/quantidade-wise")]
    public async Task<IActionResult> AtualizarQuantidadeWise(Guid id, [FromBody] QuantidadeWiseRequest req)
    {
        try { return Ok(await _service.AtualizarQuantidadeWiseAsync(id, req.Quantidade)); }
        catch (ArgumentException ex) { return BadRequest(new { mensagem = ex.Message }); }
    }

    [HttpDelete("maquinas/{id}")]
    public async Task<IActionResult> DeletarMaquina(Guid id)
    {
        await _service.DeletarMaquinaAsync(id);
        return NoContent();
    }

    // ── Campos de Máquina ─────────────────────────────────────
    [HttpGet("maquinas/{maquinaId}/campos")]
    public async Task<IActionResult> GetCamposMaquina(Guid maquinaId) =>
        Ok(await _service.GetCamposMaquinaAsync(maquinaId));

    [HttpPost("maquinas/{maquinaId}/campos")]
    public async Task<IActionResult> CriarCampoMaquina(Guid maquinaId, [FromBody] CriarCampoMaquinaRequest req) =>
        Ok(await _service.CriarCampoMaquinaAsync(maquinaId, req));

    [HttpPut("campos/{id}")]
    public async Task<IActionResult> EditarCampoMaquina(Guid id, [FromBody] EditarCampoMaquinaRequest req) =>
        Ok(await _service.EditarCampoMaquinaAsync(id, req));

    [HttpDelete("campos/{id}")]
    public async Task<IActionResult> DeletarCampoMaquina(Guid id)
    {
        await _service.DeletarCampoMaquinaAsync(id);
        return NoContent();
    }
}

public record QuantidadeWiseRequest(int Quantidade);

public record MotivoPlanejadoRequest(string Nome);
