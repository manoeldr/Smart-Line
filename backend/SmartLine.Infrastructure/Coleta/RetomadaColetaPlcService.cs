using Microsoft.EntityFrameworkCore;
using SmartLine.Core.Coleta;
using SmartLine.Core.Enums;
using SmartLine.Core.Interfaces;
using SmartLine.Infrastructure.Data;

namespace SmartLine.Infrastructure.Coleta;

/// <inheritdoc cref="IRetomadaColetaPlcService"/>
/// <remarks>
/// Mesmo raciocínio do <see cref="RetomadaColetaService"/> (WISE), reescrito aqui para aquele
/// código não ser tocado. O que muda é de onde vem a posição: no PLC, o contador e o instante
/// da última leitura ficam no próprio acompanhamento.
/// </remarks>
public class RetomadaColetaPlcService : IRetomadaColetaPlcService
{
    private readonly SmartLineDbContext _context;
    private readonly IRegistradorColeta _registrador;
    private readonly IAcompanhamentoPlcService _acompanhamentos;
    private readonly TimeProvider _tempo;
    private readonly OpcoesColetaIot _opcoes;

    public RetomadaColetaPlcService(
        SmartLineDbContext context,
        IRegistradorColeta registrador,
        IAcompanhamentoPlcService acompanhamentos,
        TimeProvider tempo,
        OpcoesColetaIot opcoes)
    {
        _context = context;
        _registrador = registrador;
        _acompanhamentos = acompanhamentos;
        _tempo = tempo;
        _opcoes = opcoes;
    }

    public async Task<IReadOnlyList<ColetaPlcRetomada>> RetomarAsync(CancellationToken cancellationToken = default)
    {
        var agora = _tempo.GetUtcNow().UtcDateTime;
        var emAndamento = await _context.Acompanhamentos
            .AsNoTracking()
            .Where(a => a.FinalizadoEm == null && a.TipoColeta == TipoColeta.Automatico)
            .OrderBy(a => a.IniciadoEm)
            .Select(a => new { a.Id, a.MaquinaLinhaId, a.IniciadoEm, a.UltimaMensagemWiseEm })
            .ToListAsync(cancellationToken);

        var retomadas = new List<ColetaPlcRetomada>();
        foreach (var a in emAndamento)
        {
            // Limpar entre uma medição e outra evita misturar o que cada uma carregou.
            _context.ChangeTracker.Clear();

            var periodoAberto = await _context.PeriodosSemComunicacao
                .AsNoTracking()
                .Where(p => p.MaquinaLinhaId == a.MaquinaLinhaId && p.Fim == null)
                .OrderBy(p => p.Inicio)
                .Select(p => (DateTime?)p.Inicio)
                .FirstOrDefaultAsync(cancellationToken);

            var evidencia = await UltimaEvidenciaAsync(a.Id, a.IniciadoEm, a.UltimaMensagemWiseEm, cancellationToken);

            // 1 e 2. Fecha a parada e marca o intervalo fora do ar. Se o PLC já estava sem
            // comunicação antes da queda, o período aberto continua (o registrador não duplica).
            await _registrador.RegistrarAsync(a.Id,
                [new ParadaEncerrada(evidencia), new ComunicacaoPerdida(evidencia)], cancellationToken);

            // 3. Viradas que ficaram para trás, uma por dia.
            await VirarDiasPerdidosAsync(a.Id, agora, cancellationToken);

            // 4. O que o coletor precisa.
            var semComunicacaoDesde = periodoAberto ?? evidencia;
            try
            {
                var coleta = await _acompanhamentos.CarregarAsync(a.Id, cancellationToken);
                retomadas.Add(new ColetaPlcRetomada(a.Id, a.MaquinaLinhaId, coleta, semComunicacaoDesde, null));
            }
            catch (InvalidOperationException ex)
            {
                retomadas.Add(new ColetaPlcRetomada(a.Id, a.MaquinaLinhaId, null, semComunicacaoDesde, ex.Message));
            }
        }

        return retomadas;
    }

    /// <summary>
    /// Último instante em que se sabe algo da máquina: última leitura do PLC, última produção
    /// gravada, início da parada em curso, início da sessão aberta ou, no mínimo, o início da
    /// medição.
    /// </summary>
    private async Task<DateTime> UltimaEvidenciaAsync(
        Guid acompanhamentoId,
        DateTime iniciadoEm,
        DateTime? ultimaLeitura,
        CancellationToken cancellationToken)
    {
        var candidatos = new List<DateTime> { iniciadoEm };
        if (ultimaLeitura is { } leitura)
            candidatos.Add(leitura);

        var sessao = await _context.Sessoes
            .AsNoTracking()
            .Include(s => s.Paradas)
            .Include(s => s.Producoes)
            .FirstOrDefaultAsync(s => s.AcompanhamentoId == acompanhamentoId
                                      && s.Status == StatusSessao.EmAndamento, cancellationToken);
        if (sessao is not null)
        {
            candidatos.Add(sessao.Inicio);
            candidatos.AddRange(sessao.Paradas.Where(p => p.Fim is null).Select(p => p.Inicio));
            candidatos.AddRange(sessao.Producoes.Select(p => p.Hora));
        }

        return candidatos.Max();
    }

    private async Task VirarDiasPerdidosAsync(Guid acompanhamentoId, DateTime agora, CancellationToken cancellationToken)
    {
        // Limite de segurança: um backend desligado por mais de um ano não deve travar a subida.
        for (var i = 0; i < 400; i++)
        {
            _context.ChangeTracker.Clear();
            var inicioSessao = await _context.Sessoes
                .Where(s => s.AcompanhamentoId == acompanhamentoId && s.Status == StatusSessao.EmAndamento)
                .Select(s => (DateTime?)s.Inicio)
                .FirstOrDefaultAsync(cancellationToken);
            if (inicioSessao is null)
                return;

            var virada = CalendarioColeta.ProximaMeiaNoiteUtc(inicioSessao.Value, _opcoes.Fuso);
            if (virada > agora)
                return;

            await _registrador.VirarDiaAsync(acompanhamentoId, virada, ProducaoPendente.Nenhuma, null, cancellationToken);
        }
    }
}
