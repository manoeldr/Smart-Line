using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartLine.API.Autorizacao;
using SmartLine.Core.Enums;
using SmartLine.Core.Interfaces;
using SmartLine.Infrastructure.Data;

namespace SmartLine.API.Controllers;

/// <summary>
/// Saiu versão nova? Só Administrador e Desenvolvedor veem o aviso — atualizar para o sistema
/// por alguns segundos, e num servidor isso para a coleta de todas as máquinas.
///
/// Aqui só se <b>consulta</b>: quem baixa e troca os arquivos é o aplicativo do computador em
/// que a pessoa está (ver a ponte do WebView2 em Form1). Numa estação, a tela vem do servidor —
/// se a troca fosse feita pela API, atualizaria o servidor em vez da estação.
/// </summary>
[ApiController]
[Route("api/atualizacao")]
[Authorize(Policy = Politicas.AdministradorOuDesenvolvedor)]
public class AtualizacaoController : ControllerBase
{
    private readonly IAtualizacaoService _atualizacao;
    private readonly SmartLineDbContext _context;

    public AtualizacaoController(IAtualizacaoService atualizacao, SmartLineDbContext context)
    {
        _atualizacao = atualizacao;
        _context = context;
    }

    /// <param name="forcar">Botão "verificar agora": ignora o cache de 3 h.</param>
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] bool forcar = false, CancellationToken cancellationToken = default)
    {
        var atualizacao = await _atualizacao.VerificarAsync(forcar, cancellationToken);

        // Quantas máquinas estão medindo agora: atualizar o servidor interrompe a coleta delas,
        // e quem decide precisa saber disso antes de clicar.
        var maquinasMedindo = await _context.Sessoes
            .CountAsync(s => s.Status == StatusSessao.EmAndamento, cancellationToken);

        return Ok(new
        {
            atualizacao.VersaoInstalada,
            atualizacao.VersaoDisponivel,
            atualizacao.TemAtualizacao,
            atualizacao.Notas,
            atualizacao.Url,
            atualizacao.TamanhoBytes,
            atualizacao.PublicadaEm,
            atualizacao.Motivo,
            atualizacao.ConsultadoEm,
            maquinasMedindo,
        });
    }
}
