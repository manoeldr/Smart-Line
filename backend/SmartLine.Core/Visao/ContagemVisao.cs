namespace SmartLine.Core.Visao;

/// <summary>Uma leitura do sistema de visão já lida do banco: o horário de origem e os acumulados.</summary>
public record LeituraContada(DateTime Horario, IReadOnlyDictionary<string, long> Contadores);

/// <param name="Hora">Início da hora cheia (UTC).</param>
/// <param name="Contadores">Quanto cada tipo contou dentro daquela hora.</param>
public record HoraVisaoDto(DateTime Hora, IReadOnlyDictionary<string, long> Contadores);

/// <param name="Totais">Quanto cada tipo contou no período.</param>
/// <param name="PorHora">Só as horas em que houve leitura, em ordem.</param>
/// <param name="Leituras">Quantas leituras entraram na conta.</param>
public record EstatisticasVisaoDto(
    IReadOnlyDictionary<string, long> Totais,
    IReadOnlyList<HoraVisaoDto> PorHora,
    DateTime? PrimeiraLeituraEm,
    DateTime? UltimaLeituraEm,
    int Leituras);

/// <summary>
/// Transforma os contadores acumulados que o sistema de visão manda em quantidade contada:
/// o que cada leitura acrescentou à anterior, somado por hora.
/// </summary>
public static class ContagemVisao
{
    /// <param name="anterior">
    /// A última leitura antes do período, que serve de ponto de partida. Sem ela (a câmera
    /// nunca tinha enviado nada), a primeira leitura do período é o ponto de partida e não conta:
    /// o acumulado dela vem de antes de o SmartLine começar a receber.
    /// </param>
    /// <param name="leituras">As leituras do período, em ordem de horário.</param>
    public static EstatisticasVisaoDto Calcular(LeituraContada? anterior, IEnumerable<LeituraContada> leituras)
    {
        var totais = new SortedDictionary<string, long>(StringComparer.Ordinal);
        var porHora = new SortedDictionary<DateTime, SortedDictionary<string, long>>();
        DateTime? primeira = null;
        DateTime? ultima = null;
        var quantidade = 0;

        var referencia = anterior?.Contadores;
        foreach (var leitura in leituras)
        {
            quantidade++;
            primeira ??= leitura.Horario;
            ultima = leitura.Horario;

            var hora = new DateTime(leitura.Horario.Year, leitura.Horario.Month, leitura.Horario.Day, leitura.Horario.Hour, 0, 0, DateTimeKind.Utc);
            if (!porHora.TryGetValue(hora, out var daHora))
                porHora[hora] = daHora = new SortedDictionary<string, long>(StringComparer.Ordinal);

            foreach (var (tipo, acumulado) in leitura.Contadores)
            {
                var contado = Acrescimo(referencia, tipo, acumulado);
                totais[tipo] = totais.GetValueOrDefault(tipo) + contado;
                daHora[tipo] = daHora.GetValueOrDefault(tipo) + contado;
            }

            referencia = leitura.Contadores;
        }

        return new EstatisticasVisaoDto(
            totais,
            porHora.Select(h => new HoraVisaoDto(h.Key, h.Value)).ToList(),
            primeira,
            ultima,
            quantidade);
    }

    /// <summary>
    /// Quanto o acumulado andou desde a leitura de referência. Contador menor que o anterior =
    /// foi zerado (botão Zerar ou reinício do sistema de visão): conta o que há desde o zero.
    /// Tipo que não existia na referência nasceu do zero: conta tudo.
    /// </summary>
    private static long Acrescimo(IReadOnlyDictionary<string, long>? referencia, string tipo, long acumulado)
    {
        if (referencia is null)
            return 0;
        if (!referencia.TryGetValue(tipo, out var antes))
            return acumulado;
        return acumulado >= antes ? acumulado - antes : acumulado;
    }
}
