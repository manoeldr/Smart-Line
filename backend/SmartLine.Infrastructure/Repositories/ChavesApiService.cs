using Microsoft.EntityFrameworkCore;
using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Interfaces;
using SmartLine.Infrastructure.Data;

namespace SmartLine.Infrastructure.Repositories;

public class ChavesApiService : IChavesApiService
{
    /// <summary>
    /// O sistema de visão chama a cada poucos segundos: o último uso é regravado no máximo
    /// uma vez por minuto, para a conferência da chave não virar uma escrita por chamada.
    /// </summary>
    private static readonly TimeSpan IntervaloUltimoUso = TimeSpan.FromMinutes(1);

    private readonly SmartLineDbContext _context;
    private readonly TimeProvider _tempo;

    public ChavesApiService(SmartLineDbContext context, TimeProvider tempo)
    {
        _context = context;
        _tempo = tempo;
    }

    public async Task<IReadOnlyList<ChaveApiDto>> ListarAsync(CancellationToken cancellationToken = default) =>
        await _context.ChavesApi
            .AsNoTracking()
            .OrderByDescending(c => c.CriadaEm)
            .Select(c => new ChaveApiDto(c.Id, c.Nome, c.Final, c.CriadaEm, c.RevogadaEm, c.UltimoUsoEm))
            .ToListAsync(cancellationToken);

    public async Task<ResultadoCadastro<ChaveApiDto>> RegistrarAsync(
        string? nome,
        string hash,
        string final,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(nome))
            return ResultadoCadastro<ChaveApiDto>.Falha("Informe para quem é a chave.");

        var nomeLimpo = nome.Trim();
        if (nomeLimpo.Length > LimitesChaveApi.TamanhoMaximoNome)
            return ResultadoCadastro<ChaveApiDto>.Falha($"O nome pode ter no máximo {LimitesChaveApi.TamanhoMaximoNome} caracteres.");

        var chave = new ChaveApi
        {
            Id = Guid.NewGuid(),
            Nome = nomeLimpo,
            Hash = hash,
            Final = final,
            CriadaEm = _tempo.GetUtcNow().UtcDateTime
        };
        _context.ChavesApi.Add(chave);
        await _context.SaveChangesAsync(cancellationToken);

        return ResultadoCadastro<ChaveApiDto>.Ok(
            new ChaveApiDto(chave.Id, chave.Nome, chave.Final, chave.CriadaEm, chave.RevogadaEm, chave.UltimoUsoEm));
    }

    public async Task<ResultadoCadastro<bool>> RevogarAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var chave = await _context.ChavesApi.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (chave is null)
            return ResultadoCadastro<bool>.Inexistente();

        if (chave.RevogadaEm is null)
        {
            chave.RevogadaEm = _tempo.GetUtcNow().UtcDateTime;
            await _context.SaveChangesAsync(cancellationToken);
        }

        return ResultadoCadastro<bool>.Ok(true);
    }

    public async Task<bool> EstaAtivaAsync(string hash, CancellationToken cancellationToken = default)
    {
        var chave = await _context.ChavesApi
            .FirstOrDefaultAsync(c => c.Hash == hash && c.RevogadaEm == null, cancellationToken);
        if (chave is null)
            return false;

        var agora = _tempo.GetUtcNow().UtcDateTime;
        if (chave.UltimoUsoEm is not { } ultimoUso || agora - ultimoUso >= IntervaloUltimoUso)
        {
            chave.UltimoUsoEm = agora;
            await _context.SaveChangesAsync(cancellationToken);
        }

        return true;
    }
}
