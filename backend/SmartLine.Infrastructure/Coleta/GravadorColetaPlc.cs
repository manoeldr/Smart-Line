using Microsoft.EntityFrameworkCore;
using SmartLine.Core.Coleta;
using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Enums;
using SmartLine.Core.Interfaces;
using SmartLine.Core.Plc;
using SmartLine.Infrastructure.Data;

namespace SmartLine.Infrastructure.Coleta;

/// <inheritdoc cref="IGravadorColetaPlc"/>
/// <remarks>
/// O <see cref="IRegistradorColeta"/> é usado como está (contadores brutos nulos: aquilo é de
/// WISE). A posição do PLC vai no próprio acompanhamento, alterado <b>antes</b> de chamar o
/// registrador: como os dois usam o mesmo contexto, a gravação dele leva tudo junto.
/// </remarks>
public class GravadorColetaPlc : IGravadorColetaPlc
{
    private readonly SmartLineDbContext _context;
    private readonly IRegistradorColeta _registrador;

    public GravadorColetaPlc(SmartLineDbContext context, IRegistradorColeta registrador)
    {
        _context = context;
        _registrador = registrador;
    }

    public Task RegistrarAsync(Guid acompanhamentoId, IReadOnlyList<EventoColeta> eventos, CancellationToken cancellationToken = default) =>
        _registrador.RegistrarAsync(acompanhamentoId, eventos, cancellationToken);

    public async Task ConsolidarAsync(
        Guid acompanhamentoId,
        DateTime instanteUtc,
        ProducaoPendente pendente,
        PosicaoColetaPlc posicao,
        IReadOnlyList<LeituraExtraPlc>? extras = null,
        CancellationToken cancellationToken = default)
    {
        await MarcarPosicaoAsync(acompanhamentoId, posicao, cancellationToken);
        await IncluirExtrasAsync(acompanhamentoId, instanteUtc, extras, cancellationToken);
        await _registrador.ConsolidarProducaoAsync(acompanhamentoId, instanteUtc, pendente, null, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken); // se o registrador não tinha o que gravar, a posição vai aqui
    }

    public async Task VirarDiaAsync(Guid acompanhamentoId, DateTime viradaUtc, ProducaoPendente pendente, PosicaoColetaPlc posicao, CancellationToken cancellationToken = default)
    {
        await MarcarPosicaoAsync(acompanhamentoId, posicao, cancellationToken);
        await _registrador.VirarDiaAsync(acompanhamentoId, viradaUtc, pendente, null, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task GuardarUltimaLeituraAsync(Guid acompanhamentoId, DateTime ultimaLeituraUtc, CancellationToken cancellationToken = default)
    {
        var acompanhamento = await EmAndamentoAsync(acompanhamentoId, cancellationToken);
        if (acompanhamento is null)
            return;

        acompanhamento.UltimaMensagemWiseEm = ultimaLeituraUtc;
        await _context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Põe no contexto, sem gravar, uma leitura extra por campo na sessão do dia. A sessão criada
    /// na virada da meia-noite ainda não tem os campos marcados: são marcados aqui, na primeira
    /// leitura dela (é por eles que o detalhe da sessão sabe quais campos mostrar).
    /// </summary>
    private async Task IncluirExtrasAsync(Guid acompanhamentoId, DateTime instanteUtc, IReadOnlyList<LeituraExtraPlc>? extras, CancellationToken cancellationToken)
    {
        if (extras is null || extras.Count == 0)
            return;

        var sessaoId = await _context.Sessoes
            .Where(s => s.AcompanhamentoId == acompanhamentoId && s.Status == StatusSessao.EmAndamento)
            .OrderByDescending(s => s.Inicio)
            .Select(s => (Guid?)s.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (sessaoId is not { } sessao)
            return; // medição finalizada: nada a gravar

        var marcados = await _context.SessoesCampo
            .Where(sc => sc.SessaoId == sessao)
            .Select(sc => sc.CampoMaquinaId)
            .ToListAsync(cancellationToken);

        foreach (var extra in extras)
        {
            if (!marcados.Contains(extra.CampoMaquinaId))
            {
                _context.SessoesCampo.Add(new SessaoCampo { Id = Guid.NewGuid(), SessaoId = sessao, CampoMaquinaId = extra.CampoMaquinaId });
                marcados.Add(extra.CampoMaquinaId);
            }

            _context.LeiturasExtra.Add(new LeituraExtra
            {
                Id = Guid.NewGuid(),
                SessaoId = sessao,
                CampoMaquinaId = extra.CampoMaquinaId,
                Hora = instanteUtc,
                Valor = extra.Valor
            });
        }
    }

    /// <summary>Altera o acompanhamento no contexto, sem gravar: quem grava é a operação que vem em seguida.</summary>
    private async Task MarcarPosicaoAsync(Guid acompanhamentoId, PosicaoColetaPlc posicao, CancellationToken cancellationToken)
    {
        var acompanhamento = await EmAndamentoAsync(acompanhamentoId, cancellationToken);
        if (acompanhamento is null)
            return; // finalizado: nada a guardar

        // A coluna tem "Wise" no nome por ter nascido no Semi Automático; o sentido é o mesmo
        // nos dois modos: quando chegou o último dado da máquina.
        if (posicao.UltimaLeituraUtc is { } ultima)
            acompanhamento.UltimaMensagemWiseEm = ultima;

        // Sem leitura ainda, mantém o que está guardado (pode ser o valor de antes de um reinício).
        if (posicao.ContadorProducao is { } producao)
            acompanhamento.UltimoContadorProducaoPlc = producao;
        if (posicao.ContadorRefugo is { } refugo)
            acompanhamento.UltimoContadorRefugoPlc = refugo;
    }

    private Task<Acompanhamento?> EmAndamentoAsync(Guid acompanhamentoId, CancellationToken cancellationToken) =>
        _context.Acompanhamentos.FirstOrDefaultAsync(a => a.Id == acompanhamentoId && a.FinalizadoEm == null, cancellationToken);
}
