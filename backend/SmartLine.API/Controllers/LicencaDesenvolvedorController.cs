// Vale também no pacote instalado (22/10): o suporte da Sanmartin, logado como Desenvolvedor,
// precisa ativar outro computador do cliente sem voltar para o escritório. A proteção é o nível
// Desenvolvedor, cuja senha deriva do segredo da licença e do MAC daquele computador — ninguém
// de fora entra. O segredo já viaja no executável (é com ele que a licença é conferida), então
// expor o gerador aqui não revela nada novo.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartLine.API.Autorizacao;
using SmartLine.Core.Interfaces;
using SmartLine.Core.Licenciamento;

namespace SmartLine.API.Controllers;

/// <summary>
/// Área do Desenvolvedor → Licença: gera a chave de um MAC (como o SmartLine.LicenseGenerator) e
/// mantém o caderninho de instalações do suporte, para não precisar guardar MAC de cabeça.
/// </summary>
[ApiController]
[Route("api/dev/licenca")]
[Authorize(Policy = Politicas.Desenvolvedor)]
public class LicencaDesenvolvedorController : ControllerBase
{
    private readonly ILicencaService _licenca;
    private readonly IInstalacoesRegistradasService _instalacoes;

    public LicencaDesenvolvedorController(ILicencaService licenca, IInstalacoesRegistradasService instalacoes)
    {
        _licenca = licenca;
        _instalacoes = instalacoes;
    }

    public sealed record SituacaoLicencaDevDto(bool LicencaAtiva, string MacPreferido, IReadOnlyList<string> MacsFisicos, string SenhaDesenvolvedor);
    public sealed record GerarChaveRequest(string MacAddress);
    public sealed record ChaveGeradaDto(string MacAddress, string Chave, string SenhaDesenvolvedor);
    public sealed record CodigoRecuperacaoRequest(string MacAddress, string Login);
    /// <param name="ValidoEm">Dia (do relógio do suporte) para o qual o código vale; a instalação aceita hoje e ontem.</param>
    public sealed record CodigoRecuperacaoDto(string MacAddress, string Login, string Codigo, string ValidoEm);

    [HttpGet]
    public async Task<ActionResult<SituacaoLicencaDevDto>> Situacao()
    {
        var status = await _licenca.ObterStatusAsync();
        var mac = _licenca.ObterMacAddress();
        return new SituacaoLicencaDevDto(status.Ativa, mac, _licenca.ObterMacsFisicos(), _licenca.GerarSenhaDesenvolvedor(mac));
    }

    [HttpPost("gerar")]
    public ActionResult<ChaveGeradaDto> Gerar([FromBody] GerarChaveRequest pedido)
    {
        if (!MacAddress.EhValido(pedido.MacAddress))
            return BadRequest(new { mensagem = "Informe o MAC com 12 caracteres hexadecimais (ex.: 00-11-22-33-44-AA)." });

        var mac = MacAddress.Normalizar(pedido.MacAddress);
        return new ChaveGeradaDto(mac, _licenca.GerarChaveEsperada(mac), _licenca.GerarSenhaDesenvolvedor(mac));
    }

    /// <summary>
    /// Código de recuperação de senha do dia, para um computador (MAC) e um login: o usuário
    /// digita em "Esqueci minha senha" na tela de login daquela instalação.
    /// </summary>
    [HttpPost("codigo-recuperacao")]
    public ActionResult<CodigoRecuperacaoDto> CodigoRecuperacao([FromBody] CodigoRecuperacaoRequest pedido)
    {
        if (!MacAddress.EhValido(pedido.MacAddress))
            return BadRequest(new { mensagem = "Informe o MAC com 12 caracteres hexadecimais (ex.: 00-11-22-33-44-AA)." });
        var login = pedido.Login?.Trim() ?? "";
        if (login.Length == 0)
            return BadRequest(new { mensagem = "Informe o login do usuário que esqueceu a senha." });

        var mac = MacAddress.Normalizar(pedido.MacAddress);
        var hoje = DateOnly.FromDateTime(DateTime.Now);
        return new CodigoRecuperacaoDto(mac, login, _licenca.GerarCodigoRecuperacao(mac, login, hoje), hoje.ToString("yyyy-MM-dd"));
    }

    // ── Caderninho de instalações ────────────────────────────────────────────────────────
    // Só o MAC e a identificação ficam no banco; chave e senha saem derivadas ao listar.

    [HttpGet("instalacoes")]
    public async Task<ActionResult<IList<InstalacaoRegistradaDto>>> Instalacoes(CancellationToken ct) =>
        Ok(await _instalacoes.ListarAsync(ct));

    [HttpPost("instalacoes")]
    public async Task<ActionResult<InstalacaoRegistradaDto>> SalvarInstalacao([FromBody] SalvarInstalacaoRequest pedido, CancellationToken ct)
    {
        try
        {
            return Ok(await _instalacoes.SalvarAsync(pedido, ct));
        }
        catch (MacInvalidoException e)
        {
            return BadRequest(new { mensagem = e.Message });
        }
        catch (MacJaRegistradoException e)
        {
            return BadRequest(new { mensagem = e.Message });
        }
        catch (KeyNotFoundException e)
        {
            return NotFound(new { mensagem = e.Message });
        }
    }

    [HttpDelete("instalacoes/{id}")]
    public async Task<IActionResult> RemoverInstalacao(Guid id, CancellationToken ct)
    {
        await _instalacoes.RemoverAsync(id, ct);
        return NoContent();
    }
}
