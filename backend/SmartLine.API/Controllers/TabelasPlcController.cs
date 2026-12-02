using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartLine.API.Autorizacao;
using SmartLine.Core.Interfaces;

namespace SmartLine.API.Controllers;

/// <summary>
/// Cadastro das tabelas de PLC (Configurações → Tabelas de PLC, ADR 0012): o que ler de um PLC
/// e como interpretar o status, para o Modo Automático.
///
/// <b>Ler</b> é de quem opera medição (Administrador, Desenvolvedor e Auditor): o Auditor
/// precisa escolher uma tabela ao iniciar. <b>Criar, editar, copiar e excluir</b> é só de
/// Administrador e Desenvolvedor.
/// </summary>
[ApiController]
[Route("api/configuracao/tabelas-plc")]
[Authorize(Policy = Politicas.Operacao)]
public class TabelasPlcController : ControllerBase
{
    private readonly ITabelasPlcService _tabelas;

    public TabelasPlcController(ITabelasPlcService tabelas)
    {
        _tabelas = tabelas;
    }

    /// <summary>Todas as tabelas, por nome, já com os dados e os status (na ordem em que o usuário deixou).</summary>
    [HttpGet]
    public async Task<IActionResult> Listar(CancellationToken cancellationToken) =>
        Ok(await _tabelas.ListarAsync(cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Obter(Guid id, CancellationToken cancellationToken) =>
        await _tabelas.ObterAsync(id, cancellationToken) is { } tabela ? Ok(tabela) : NotFound();

    /// <summary>Cria uma tabela do zero. Tabela inválida ou nome repetido: 400 com a mensagem para a tela.</summary>
    [HttpPost]
    [Authorize(Policy = Politicas.AdministradorOuDesenvolvedor)]
    public Task<IActionResult> Criar([FromBody] SalvarTabelaPlcRequest request, CancellationToken cancellationToken) =>
        SalvarAsync(request with { Id = null }, cancellationToken);

    /// <summary>
    /// Substitui o conteúdo da tabela (nome, dados e status, na ordem enviada). Não afeta
    /// medição em andamento: cada uma guarda a própria cópia.
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = Politicas.AdministradorOuDesenvolvedor)]
    public Task<IActionResult> Editar(Guid id, [FromBody] SalvarTabelaPlcRequest request, CancellationToken cancellationToken) =>
        SalvarAsync(request with { Id = id }, cancellationToken);

    /// <summary>Cria uma tabela igual, com o nome "… (cópia)", para ajustar a partir dela.</summary>
    [HttpPost("{id:guid}/copiar")]
    [Authorize(Policy = Politicas.AdministradorOuDesenvolvedor)]
    public async Task<IActionResult> Copiar(Guid id, CancellationToken cancellationToken) =>
        await _tabelas.CopiarAsync(id, cancellationToken) is { } copia ? Ok(copia) : NotFound();

    /// <summary>Exclui a tabela. Sempre permitido: nenhuma medição depende do cadastro.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Politicas.AdministradorOuDesenvolvedor)]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken cancellationToken) =>
        await _tabelas.ExcluirAsync(id, cancellationToken) ? NoContent() : NotFound();

    private async Task<IActionResult> SalvarAsync(SalvarTabelaPlcRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return await _tabelas.SalvarAsync(request, cancellationToken) is { } tabela ? Ok(tabela) : NotFound();
        }
        catch (TabelaPlcInvalidaException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }
}
