using Microsoft.EntityFrameworkCore;
using SmartLine.Core.Interfaces;
using SmartLine.Infrastructure.Data;

namespace SmartLine.Infrastructure.Repositories;

/// <inheritdoc cref="IGuardaDeMedicao"/>
public class GuardaDeMedicao : IGuardaDeMedicao
{
    private readonly SmartLineDbContext _context;

    public GuardaDeMedicao(SmartLineDbContext context)
    {
        _context = context;
    }

    public async Task GarantirPodeOperarAsync(Guid sessaoId, OrigemDoPedido origem, CancellationToken cancellationToken = default)
    {
        var computador = await _context.Sessoes
            .Where(s => s.Id == sessaoId)
            .Select(s => s.IniciadaNoComputador)
            .FirstOrDefaultAsync(cancellationToken);

        Conferir(computador, origem);
    }

    public async Task GarantirPodeOperarPelaParadaAsync(Guid paradaId, OrigemDoPedido origem, CancellationToken cancellationToken = default)
    {
        var computador = await _context.Paradas
            .Where(p => p.Id == paradaId)
            .Select(p => p.Sessao.IniciadaNoComputador)
            .FirstOrDefaultAsync(cancellationToken);

        Conferir(computador, origem);
    }

    private static void Conferir(string? iniciadaNoComputador, OrigemDoPedido origem)
    {
        if (!origem.PodeOperar(iniciadaNoComputador))
            throw new MedicaoDeOutroComputadorException(iniciadaNoComputador!);
    }
}
