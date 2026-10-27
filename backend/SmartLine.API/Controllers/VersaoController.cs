using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartLine.Core.Interfaces;

namespace SmartLine.API.Controllers;

/// <summary>
/// Versão deste servidor, para a barra do topo de quem está no navegador (no aplicativo
/// instalado a versão vem da ponte do WebView2). Qualquer usuário entrado — fica fora do
/// AtualizacaoController porque lá só Administrador e Desenvolvedor passam.
/// </summary>
[ApiController]
[Route("api/versao")]
[Authorize]
public class VersaoController : ControllerBase
{
    private readonly IAtualizacaoService _atualizacao;

    public VersaoController(IAtualizacaoService atualizacao)
    {
        _atualizacao = atualizacao;
    }

    [HttpGet]
    public IActionResult Get() => Ok(new { versao = _atualizacao.VersaoInstalada });
}
