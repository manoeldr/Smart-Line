using Microsoft.AspNetCore.Mvc;
using SmartLine.Core.Interfaces;

namespace SmartLine.API.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var resultado = await _authService.LoginAsync(request.Login, request.Senha);
        if (resultado is null)
            return Unauthorized(new { mensagem = "Login ou senha inválidos" });

        return Ok(resultado);
    }

    /// <summary>
    /// "Esqueci minha senha": o suporte gera o código do dia para este computador e este login
    /// (Desenvolvedor → Licença ou LicenseGenerator); o usuário digita aqui com a senha nova.
    /// A resposta de erro é uma só, de propósito: não diz se o login existe.
    /// </summary>
    [HttpPost("recuperar-senha")]
    public async Task<IActionResult> RecuperarSenha([FromBody] RecuperarSenhaRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.NovaSenha) || request.NovaSenha.Length < 4)
            return BadRequest(new { mensagem = "A senha nova precisa ter pelo menos 4 caracteres." });

        var ok = await _authService.RedefinirSenhaComCodigoAsync(request.Login?.Trim() ?? "", request.Codigo ?? "", request.NovaSenha);
        if (!ok)
            return BadRequest(new { mensagem = "Código de recuperação inválido para este usuário, este computador ou esta data." });
        return NoContent();
    }
}

public record LoginRequest(string Login, string Senha);
public record RecuperarSenhaRequest(string Login, string Codigo, string NovaSenha);
