namespace SmartLine.Core.Interfaces;

/// <summary>
/// Retoma as medições automáticas (pelo PLC) que estavam em andamento quando o backend parou.
/// É o par do <see cref="IRetomadaColetaService"/> do Semi Automático, em classe separada.
///
/// Para cada medição: fecha a parada em curso e marca como sem comunicação a partir do último
/// instante em que se sabia algo da máquina, e faz as viradas de dia que passaram com o backend
/// desligado. A produção feita nesse intervalo é creditada quando o PLC responder de novo
/// (diferença do contador desde a última posição guardada), como produção sem comunicação.
/// </summary>
public interface IRetomadaColetaPlcService
{
    /// <summary>Chamado uma vez, na subida do coletor. Uma medição com problema não impede as outras.</summary>
    Task<IReadOnlyList<ColetaPlcRetomada>> RetomarAsync(CancellationToken cancellationToken = default);
}

/// <param name="Coleta">O que o coletor precisa para continuar; nulo quando <paramref name="Erro"/> vem preenchido.</param>
/// <param name="SemComunicacaoDesdeUtc">A partir de quando a máquina está sem comunicação.</param>
/// <param name="Erro">Por que esta medição não pôde ser retomada (ex.: configuração guardada ilegível).</param>
public sealed record ColetaPlcRetomada(
    Guid AcompanhamentoId,
    Guid MaquinaLinhaId,
    ColetaPlcCarregada? Coleta,
    DateTime SemComunicacaoDesdeUtc,
    string? Erro);
