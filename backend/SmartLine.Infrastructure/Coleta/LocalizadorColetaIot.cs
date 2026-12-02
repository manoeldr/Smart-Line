using Microsoft.EntityFrameworkCore;
using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Enums;
using SmartLine.Core.Interfaces;
using SmartLine.Infrastructure.Data;

namespace SmartLine.Infrastructure.Coleta;

public class LocalizadorColetaIot : ILocalizadorColetaIot
{
    private readonly SmartLineDbContext _context;

    public LocalizadorColetaIot(SmartLineDbContext context)
    {
        _context = context;
    }

    public async Task<WiseLocalizado?> MaquinaDoWiseAsync(string enderecoIp, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(enderecoIp))
            return null;

        return await _context.AcompanhamentoWises
            .AsNoTracking()
            .Where(w => w.EmUso && w.EnderecoIp == enderecoIp && w.Acompanhamento.FinalizadoEm == null)
            .Select(w => new WiseLocalizado(w.Acompanhamento.MaquinaLinhaId, w.Numero))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<ColetaEmAndamento?> ColetaEmAndamentoAsync(Guid maquinaLinhaId, CancellationToken cancellationToken = default) =>
        await EmAndamento(maquinaLinhaId).FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<ColetaEmAndamento>> ColetasEmAndamentoAsync(CancellationToken cancellationToken = default) =>
        await EmAndamento(null).ToListAsync(cancellationToken);

    public async Task<Guid?> MaquinaDoAcompanhamentoAsync(Guid acompanhamentoId, CancellationToken cancellationToken = default) =>
        await _context.Acompanhamentos
            .AsNoTracking()
            .Where(a => a.Id == acompanhamentoId)
            .Select(a => (Guid?)a.MaquinaLinhaId)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<Guid?> MaquinaDoCatalogoAsync(Guid maquinaLinhaId, CancellationToken cancellationToken = default) =>
        await _context.MaquinasLinha
            .AsNoTracking()
            .Where(m => m.Id == maquinaLinhaId)
            .Select(m => (Guid?)m.MaquinaId)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<WiseEmMedicao>> WisesEmMedicaoAsync(CancellationToken cancellationToken = default) =>
        await Wises(_context.AcompanhamentoWises.Where(w => w.EmUso && w.Acompanhamento.FinalizadoEm == null))
            .ToListAsync(cancellationToken);

    public async Task<WiseEmMedicao?> WiseEmMedicaoAsync(string enderecoIp, CancellationToken cancellationToken = default) =>
        await Wises(_context.AcompanhamentoWises.Where(w => w.EmUso && w.EnderecoIp == enderecoIp && w.Acompanhamento.FinalizadoEm == null))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task RegistrarUltimaMensagemAsync(string enderecoIp, DateTime instanteUtc, CancellationToken cancellationToken = default)
    {
        await _context.AcompanhamentoWises
            .Where(w => w.EmUso && w.EnderecoIp == enderecoIp)
            .ExecuteUpdateAsync(s => s.SetProperty(w => w.UltimaMensagemEm, instanteUtc), cancellationToken);
        // A coluna antiga segue o WISE 1 (telas que mostram "o WISE da máquina")
        await _context.Acompanhamentos
            .Where(a => a.FinalizadoEm == null && a.EnderecoIpWise == enderecoIp)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.UltimaMensagemWiseEm, instanteUtc), cancellationToken);
    }

    // Filtro antes da projeção: depois do construtor o EF não consegue mais traduzir.
    // As datas já saem em UTC (conversor do contexto).
    private static IQueryable<WiseEmMedicao> Wises(IQueryable<AcompanhamentoWise> consulta) =>
        consulta
            .AsNoTracking()
            .OrderBy(w => w.AcompanhamentoId).ThenBy(w => w.Numero)
            .Select(w => new WiseEmMedicao(
                w.EnderecoIp,
                w.AcompanhamentoId,
                w.Acompanhamento.MaquinaLinhaId,
                w.Acompanhamento.MaquinaLinha.MaquinaId,
                w.Acompanhamento.MaquinaLinha.Maquina.Nome,
                w.Acompanhamento.MaquinaLinha.Linha.Nome,
                w.Acompanhamento.MaquinaLinha.Linha.Cliente.Nome,
                w.Acompanhamento.Usuario.Nome,
                w.Acompanhamento.IniciadoEm,
                w.UltimaMensagemEm,
                w.Numero,
                w.Acompanhamento.Wises.Count));

    private IQueryable<ColetaEmAndamento> EmAndamento(Guid? maquinaLinhaId) =>
        _context.Acompanhamentos
            .AsNoTracking()
            .Where(a => a.FinalizadoEm == null && a.TipoColeta == TipoColeta.SemiAutomatico // só as de WISE: as do PLC têm coletor próprio
                        && (maquinaLinhaId == null || a.MaquinaLinhaId == maquinaLinhaId))
            .Select(a => new ColetaEmAndamento(a.Id, a.MaquinaLinhaId, DateTime.SpecifyKind(a.IniciadoEm, DateTimeKind.Utc)));
}
