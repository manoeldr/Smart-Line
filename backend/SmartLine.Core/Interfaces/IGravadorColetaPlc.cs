using SmartLine.Core.Coleta;

namespace SmartLine.Core.Interfaces;

/// <summary>
/// Onde a coleta pelo PLC grava. Por baixo usa o mesmo <see cref="IRegistradorColeta"/> do
/// Semi Automático (paradas, comunicação, produção, virada do dia) e acrescenta o que é só do
/// PLC: guardar no acompanhamento até onde a leitura chegou, para retomar depois de um reinício.
/// </summary>
public interface IGravadorColetaPlc
{
    /// <summary>Grava paradas e comunicação. Sem sessão em andamento (medição finalizada), descarta sem erro.</summary>
    Task RegistrarAsync(Guid acompanhamentoId, IReadOnlyList<EventoColeta> eventos, CancellationToken cancellationToken = default);

    /// <summary>
    /// Grava a produção acumulada como uma leitura e, <b>na mesma gravação</b>, a posição dos
    /// contadores. Juntos de propósito: guardar o contador sem a produção perderia garrafas num
    /// reinício; guardar a produção sem o contador contaria as mesmas garrafas duas vezes.
    /// </summary>
    Task ConsolidarAsync(Guid acompanhamentoId, DateTime instanteUtc, ProducaoPendente pendente, PosicaoColetaPlc posicao, CancellationToken cancellationToken = default);

    /// <summary>Virada do dia (fecha a sessão na meia-noite e abre a do novo dia), com a posição dos contadores.</summary>
    Task VirarDiaAsync(Guid acompanhamentoId, DateTime viradaUtc, ProducaoPendente pendente, PosicaoColetaPlc posicao, CancellationToken cancellationToken = default);

    /// <summary>
    /// Só o instante da última leitura boa, sem mexer nos contadores. Gravado a cada minuto: é
    /// até onde se sabe o que a máquina fazia se o backend cair.
    /// </summary>
    Task GuardarUltimaLeituraAsync(Guid acompanhamentoId, DateTime ultimaLeituraUtc, CancellationToken cancellationToken = default);
}

/// <summary>Até onde a leitura do PLC chegou.</summary>
/// <param name="UltimaLeituraUtc">Instante da última leitura boa; nulo se ainda não houve nenhuma.</param>
/// <param name="ContadorProducao">Valor bruto do contador nessa leitura; nulo se a tabela não lê ou ainda não houve leitura.</param>
public readonly record struct PosicaoColetaPlc(DateTime? UltimaLeituraUtc, long? ContadorProducao, long? ContadorRefugo);
