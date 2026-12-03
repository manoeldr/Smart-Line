namespace SmartLine.Core.Plc;

/// <summary>
/// Como uma máquina está sendo acompanhada pelo PLC: tabela, multiplicador, tempos e os
/// motivos de parada de cada sinal de parada. Validada na construção; depois é imutável.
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

    /// <summary>
    /// Motivo de parada da máquina para cada linha de parada da tabela, pelo texto da linha
    /// (sem diferenciar maiúsculas).
    /// </summary>
    public IReadOnlyDictionary<string, Guid> MotivosPorLinha { get; }

    /// <summary>
    /// Campo de coleta da máquina para cada linha "só mostrar" da tabela, pelo texto da linha
    /// (sem diferenciar maiúsculas). É onde o valor lido é gravado.
    /// </summary>
    public IReadOnlyDictionary<string, Guid> CamposPorLinha { get; }

    /// <exception cref="ArgumentException">
    /// Tabela com linha sem "usar como", multiplicador menor que 1 ou tempo inválido.
    /// </exception>
    public ConfiguracaoColetaPlc(
        TabelaPlc tabela,
        int multiplicador,
        TimeSpan tempoDeteccaoParada,
        TimeSpan tempoSemComunicacao,
        IReadOnlyDictionary<string, Guid>? motivosPorLinha = null,
        IReadOnlyDictionary<string, Guid>? camposPorLinha = null)
    {
        var semUso = tabela.LinhasSemUso;
        if (semUso.Count > 0)
        {
            var textos = string.Join(", ", semUso.Select(l => l.Texto));
            throw new ArgumentException(
                $"A tabela \"{tabela.Nome}\" tem linhas sem \"usar como\": {textos}. Defina antes de iniciar a medição.",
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
        MotivosPorLinha = new Dictionary<string, Guid>(
            motivosPorLinha ?? new Dictionary<string, Guid>(), StringComparer.OrdinalIgnoreCase);
        CamposPorLinha = new Dictionary<string, Guid>(
            camposPorLinha ?? new Dictionary<string, Guid>(), StringComparer.OrdinalIgnoreCase);
    }
}
