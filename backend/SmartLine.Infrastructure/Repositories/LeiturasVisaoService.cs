using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Interfaces;
using SmartLine.Core.Visao;
using SmartLine.Infrastructure.Data;

namespace SmartLine.Infrastructure.Repositories;

public class LeiturasVisaoService : ILeiturasVisaoService
{
    private readonly SmartLineDbContext _context;
    private readonly TimeProvider _tempo;

    public LeiturasVisaoService(SmartLineDbContext context, TimeProvider tempo)
    {
        _context = context;
        _tempo = tempo;
    }

    public async Task<ResultadoGravacaoLeituras> GravarAsync(
        IReadOnlyList<LeituraVisaoNova> leituras,
        CancellationToken cancellationToken = default)
    {
        if (leituras.Count == 0)
            return new ResultadoGravacaoLeituras(0, 0, []);

        var codigos = leituras.Select(l => l.Equipamento).Distinct().ToList();
        var equipamentos = await _context.EquipamentosVisao
            .AsNoTracking()
            .Where(e => codigos.Contains(e.Codigo))
            .ToDictionaryAsync(e => e.Codigo, e => e.Id, cancellationToken);

        var ids = leituras.Select(l => l.Id).Distinct().ToList();

        // Duas chamadas com a mesma leitura ao mesmo tempo (reenvio em cima de um envio lento):
        // a chave da tabela recusa a segunda gravação. Nesse caso refaz uma vez, já enxergando
        // o que a outra chamada gravou.
        for (var tentativa = 1; ; tentativa++)
        {
            var jaVistas = (await _context.LeiturasVisao
                    .AsNoTracking()
                    .Where(l => ids.Contains(l.Id))
                    .Select(l => l.Id)
                    .ToListAsync(cancellationToken))
                .ToHashSet();

            var recebidaEm = _tempo.GetUtcNow().UtcDateTime;
            var aceitas = 0;
            var repetidas = 0;
            var recusadas = new List<LeituraVisaoRecusada>();

            foreach (var leitura in leituras)
            {
                if (!equipamentos.TryGetValue(leitura.Equipamento, out var equipamentoId))
                {
                    recusadas.Add(new LeituraVisaoRecusada(leitura.Id.ToString(), $"Equipamento {leitura.Equipamento} não cadastrado"));
                    continue;
                }

                // Add devolve falso para o que já está no banco e para o que se repete no próprio lote.
                if (!jaVistas.Add(leitura.Id))
                {
                    repetidas++;
                    continue;
                }

                _context.LeiturasVisao.Add(new LeituraVisao
                {
                    Id = leitura.Id,
                    EquipamentoVisaoId = equipamentoId,
                    Horario = leitura.HorarioUtc,
                    RecebidaEm = recebidaEm,
                    Contadores = leitura.ContadoresJson
                });
                aceitas++;
            }

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
                return new ResultadoGravacaoLeituras(aceitas, repetidas, recusadas);
            }
            catch (DbUpdateException) when (tentativa == 1)
            {
                _context.ChangeTracker.Clear();
            }
        }
    }

    public async Task<IReadOnlyList<SituacaoEquipamentoVisaoDto>> SituacaoAsync(
        Guid? linhaId,
        CancellationToken cancellationToken = default)
    {
        var cadastrados = await _context.EquipamentosVisao
            .AsNoTracking()
            .Where(e => linhaId == null || e.LinhaId == linhaId)
            .Select(e => new
            {
                e.Id,
                e.Codigo,
                e.Nome,
                e.LinhaId,
                e.DepoisDaMaquinaLinhaId,
                DepoisDaMaquina = e.DepoisDaMaquinaLinha != null ? e.DepoisDaMaquinaLinha.Maquina.Nome : null,
                Ordem = e.DepoisDaMaquinaLinha != null ? (int?)e.DepoisDaMaquinaLinha.Ordem : null,
                TemCamera = e.EnderecoSistema != null
            })
            .ToListAsync(cancellationToken);

        // Na ordem da linha: primeiro as do início (sem máquina antes), depois pela ordem da
        // máquina de onde sai o transporte; no mesmo trecho, pelo código.
        var equipamentos = cadastrados
            .OrderBy(e => e.Ordem ?? int.MinValue)
            .ThenBy(e => e.Codigo, StringComparer.Ordinal)
            .ToList();

        var agora = _tempo.GetUtcNow().UtcDateTime;
        var situacoes = new List<SituacaoEquipamentoVisaoDto>(equipamentos.Count);
        foreach (var e in equipamentos)
        {
            // As duas consultas vão pelos índices (equipamento, horário) e (equipamento, em).
            var leitura = await _context.LeiturasVisao
                .AsNoTracking()
                .Where(l => l.EquipamentoVisaoId == e.Id)
                .OrderByDescending(l => l.Horario)
                .Select(l => new { l.Horario, l.RecebidaEm, l.Contadores })
                .FirstOrDefaultAsync(cancellationToken);

            var zeramento = await _context.ZeramentosVisao
                .AsNoTracking()
                .Where(z => z.EquipamentoVisaoId == e.Id)
                .OrderByDescending(z => z.Em)
                .Select(z => new { z.Em, Por = z.Usuario.Nome })
                .FirstOrDefaultAsync(cancellationToken);

            situacoes.Add(new SituacaoEquipamentoVisaoDto(
                e.Id, e.Codigo, e.Nome, e.LinhaId, e.DepoisDaMaquinaLinhaId, e.DepoisDaMaquina,
                leitura is null ? null : LerContadores(leitura.Contadores),
                leitura?.Horario,
                leitura?.RecebidaEm,
                leitura is null || agora - leitura.RecebidaEm > LimitesEquipamentoVisao.SemComunicacaoApos,
                e.TemCamera,
                zeramento?.Em,
                zeramento?.Por));
        }
        return situacoes;
    }

    public async Task<EstatisticasVisaoDto?> EstatisticasAsync(
        Guid equipamentoId,
        DateTime inicioUtc,
        DateTime fimUtc,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.EquipamentosVisao.AsNoTracking().AnyAsync(e => e.Id == equipamentoId, cancellationToken))
            return null;

        // A última leitura antes do período é o ponto de partida da primeira do período.
        var anterior = await _context.LeiturasVisao
            .AsNoTracking()
            .Where(l => l.EquipamentoVisaoId == equipamentoId && l.Horario < inicioUtc)
            .OrderByDescending(l => l.Horario)
            .Select(l => new { l.Horario, l.Contadores })
            .FirstOrDefaultAsync(cancellationToken);

        var doPeriodo = await _context.LeiturasVisao
            .AsNoTracking()
            .Where(l => l.EquipamentoVisaoId == equipamentoId && l.Horario >= inicioUtc && l.Horario <= fimUtc)
            .OrderBy(l => l.Horario)
            .Select(l => new { l.Horario, l.Contadores })
            .ToListAsync(cancellationToken);

        return ContagemVisao.Calcular(
            anterior is null ? null : new LeituraContada(anterior.Horario, LerContadores(anterior.Contadores)),
            doPeriodo.Select(l => new LeituraContada(l.Horario, LerContadores(l.Contadores))));
    }

    private static Dictionary<string, long> LerContadores(string json) =>
        JsonSerializer.Deserialize<Dictionary<string, long>>(json) ?? new Dictionary<string, long>();
}
