using Microsoft.EntityFrameworkCore;
using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Interfaces;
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
}
