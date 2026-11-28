using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SmartLine.Core.Interfaces;
using SmartLine.Integracoes.ChavesApi;

namespace SmartLine.API.Autorizacao;

/// <summary>
/// Endpoint chamado por uma aplicação externa, e não por um usuário: no lugar do login, exige
/// uma chave de API válida no cabeçalho <c>X-Api-Key</c>. Sem ela (ou com ela revogada), 401 —
/// antes de o corpo ser lido.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class ExigeChaveDeApiAttribute : Attribute, IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var http = context.HttpContext;
        var chave = http.Request.Headers[ChaveDeApi.Cabecalho].ToString();
        var chaves = http.RequestServices.GetRequiredService<IChavesApiService>();

        if (string.IsNullOrWhiteSpace(chave)
            || !await chaves.EstaAtivaAsync(ChaveDeApi.Hash(chave), http.RequestAborted))
        {
            context.Result = new UnauthorizedObjectResult(new { mensagem = "Chave de API ausente, errada ou revogada." });
        }
    }
}
