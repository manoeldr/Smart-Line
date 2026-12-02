namespace SmartLine.Core.Plc;

/// <summary>
/// Como uma máquina está sendo acompanhada pelo PLC: tabela, multiplicador, tempos e os
/// motivos de parada de cada status. Validada na construção; depois é imutável.
/// </summary>
public sealed class ConfiguracaoColetaPlc
{
    public TabelaPlc Tabela { get; }

    /// <summary>Garrafas por unidade contada no PLC (ex.: garrafas por palete).</summary>
    public int Multiplicador { get; }

    /// <summary>
    /// Z: tempo que o status precisa ficar fora de "rodando" para virar parada. A parada é
    /// registrada com início no instante em que o status mudou; as mais curtas que Z não
    /// viram registro (contam como tempo rodando). Zero registra toda parada.
    /// </summary>
    public TimeSpan TempoDeteccaoParada { get; }

    /// <summary>Tempo sem nenhuma leitura para considerar a comunicação perdida.</summary>
    public TimeSpan TempoSemComunicacao { get; }

    /// <summary>Motivo de parada da máquina para cada valor de status da tabela.</summary>
    public IReadOnlyDictionary<long, Guid> MotivosPorStatus { get; }

    /// <exception cref="ArgumentException">
    /// Tabela com status sem "conta como", multiplicador menor que 1 ou tempo inválido.
    /// </exception>
    public ConfiguracaoColetaPlc(
        TabelaPlc tabela,
        int multiplicador,
        TimeSpan tempoDeteccaoParada,
        TimeSpan tempoSemComunicacao,
        IReadOnlyDictionary<long, Guid>? motivosPorStatus = null)
    {
        var semClassificacao = tabela.StatusSemClassificacao;
        if (semClassificacao.Count > 0)
        {
            var textos = string.Join(", ", semClassificacao.Select(s => s.Texto));
            throw new ArgumentException(
                $"A tabela \"{tabela.Nome}\" tem status sem \"conta como\": {textos}. Defina antes de iniciar a medição.",
                nameof(tabela));
        }

        if (multiplicador < 1)
            throw new ArgumentException("Multiplicador precisa ser 1 ou mais.", nameof(multiplicador));
        if (tempoDeteccaoParada < TimeSpan.Zero)
            throw new ArgumentException("Tempo de detecção de parada não pode ser negativo.", nameof(tempoDeteccaoParada));
        if (tempoSemComunicacao <= TimeSpan.Zero)
            throw new ArgumentException("Tempo sem comunicação precisa ser positivo.", nameof(tempoSemComunicacao));

        Tabela = tabela;
        Multiplicador = multiplicador;
        TempoDeteccaoParada = tempoDeteccaoParada;
        TempoSemComunicacao = tempoSemComunicacao;
        MotivosPorStatus = motivosPorStatus ?? new Dictionary<long, Guid>();
    }
}
