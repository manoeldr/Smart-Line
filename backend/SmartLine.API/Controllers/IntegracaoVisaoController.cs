using Microsoft.AspNetCore.Mvc;
using SmartLine.API.Autorizacao;
using SmartLine.Integracoes.Visao;

namespace SmartLine.API.Controllers;

/// <summary>
/// O que o sistema de visão chama no SmartLine. É a parte pública do contrato de integração
/// (documento "SLS — Contrato de integração: sistema de visão"): rota com versão, e qualquer
/// mudança que quebre quem já envia sai como <c>v2</c>.
///
/// **Sem [Authorize] de propósito**: quem chama é uma aplicação, não um usuário. No lugar do
/// login vale a chave de API (<see cref="ExigeChaveDeApiAttribute"/>). A licença continua
/// valendo: o middleware bloqueia tudo em /api numa máquina não licenciada.
/// </summary>
[ApiController]
[Route("api/v1/integracoes/visao")]
public class IntegracaoVisaoController : ControllerBase
{
    private readonly ReceptorLeiturasVisao _receptor;

    public IntegracaoVisaoController(ReceptorLeiturasVisao receptor)
    {
        _receptor = receptor;
    }

    /// <summary>
    /// Recebe de 1 a 500 leituras. Cada uma é avaliada separadamente: as boas são gravadas
    /// mesmo que outras sejam recusadas, e a resposta diz o que aconteceu com cada uma.
    /// </summary>
    [HttpPost("leituras")]
    [ExigeChaveDeApi]
    [RequestSizeLimit(1_000_000)] // 500 leituras ficam bem abaixo disso; acima, 413 sem ler o corpo
    public async Task<IActionResult> Leituras([FromBody] LoteLeiturasVisao lote, CancellationToken cancellationToken)
    {
        var resultado = await _receptor.ReceberAsync(lote, cancellationToken);
        return resultado.Situacao switch
        {
            SituacaoRecebimento.Processado => Ok(resultado.Resposta),
            SituacaoRecebimento.LoteGrandeDemais => StatusCode(StatusCodes.Status413PayloadTooLarge, new { mensagem = resultado.Mensagem }),
            _ => BadRequest(new { mensagem = resultado.Mensagem })
        };
    }
}
