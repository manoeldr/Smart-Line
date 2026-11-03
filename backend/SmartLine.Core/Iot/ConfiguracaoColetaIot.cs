namespace SmartLine.Core.Iot;

/// <summary>
/// Canal marcado para leitura na medição.
/// </summary>
/// <param name="Multiplicador">
/// Garrafas por pulso, só para contadores. Ex.: sensor que conta caixas de 12
/// garrafas → 12. A produção é sempre medida em garrafas.
/// </param>
/// <param name="Wise">Em qual dos WISE da máquina (1 com um WISE só).</param>
public sealed record CanalMedicao(CanalWise Canal, int Multiplicador = 1, int Wise = 1)
{
    public EntradaWise Entrada => EntradaWise.De(Canal, Wise);
}

/// <summary>
/// Como uma máquina está sendo acompanhada: canais lidos (por WISE), multiplicadores,
/// tempos e regras. Validada na construção; depois é imutável.
/// </summary>
public sealed class ConfiguracaoColetaIot
{
    /// <summary>Contadores lidos (produção e rejeito) e seus multiplicadores.</summary>
    public IReadOnlyDictionary<EntradaWise, int> Multiplicadores { get; }

    /// <summary>Sensores de estado lidos (S1, S4, S7, S8 marcados, em cada WISE).</summary>
    public IReadOnlySet<EntradaWise> SensoresLidos { get; }

    /// <summary>Números dos WISE em uso na medição (cada um precisa publicar; ver sem comunicação).</summary>
    public IReadOnlySet<int> Wises { get; }

    /// <summary>
    /// Tempo sem incremento de produção para considerar a máquina parada (Z).
    /// Precisa ser maior que o filtro dos sensores de estado no WISE (10 s),
    /// senão a parada nasce não classificada antes de o sensor confirmar a
    /// causa e é reclassificada segundos depois.
    /// </summary>
    public TimeSpan TempoDeteccaoParada { get; }

    /// <summary>Tempo sem nenhuma mensagem de um WISE para considerar a comunicação perdida.</summary>
    public TimeSpan TempoSemComunicacao { get; }

    /// <summary>
    /// Regras já ordenadas por prioridade. Cada regra é de um WISE e só olha os sensores dele;
    /// as de WISE que não estão na medição ficam de fora.
    /// </summary>
    public IReadOnlyList<Regra> Regras { get; }

    /// <exception cref="ArgumentException">
    /// Nenhum contador de produção marcado, canal repetido, multiplicador
    /// inválido, número de WISE inválido ou tempo não positivo.
    /// </exception>
    public ConfiguracaoColetaIot(
        IEnumerable<CanalMedicao> canais,
        TimeSpan tempoDeteccaoParada,
        TimeSpan tempoSemComunicacao,
        IEnumerable<Regra> regras)
    {
        var lista = canais.ToList();
        var foraDaFaixa = lista.FirstOrDefault(c => !EntradaWise.NumeroValido(c.Wise));
        if (foraDaFaixa is not null)
            throw new ArgumentException($"WISE {foraDaFaixa.Wise} não existe: o número vai de 1 a {EntradaWise.Maximo}.", nameof(canais));

        var repetido = lista.GroupBy(c => c.Entrada).FirstOrDefault(g => g.Count() > 1);
        if (repetido is not null)
            throw new ArgumentException($"Entrada {repetido.Key} marcada mais de uma vez.", nameof(canais));

        var multiplicadores = new Dictionary<EntradaWise, int>();
        var sensores = new HashSet<EntradaWise>();
        foreach (var c in lista)
        {
            var def = MapaWise.Definicao(c.Canal);
            if (def.Tipo == TipoCanal.Contador)
            {
                if (c.Multiplicador < 1)
                    throw new ArgumentException($"Multiplicador de {c.Entrada} precisa ser 1 ou mais.", nameof(canais));
                multiplicadores[c.Entrada] = c.Multiplicador;
            }
            else
            {
                sensores.Add(c.Entrada);
            }
        }

        // A parada é detectada pelo contador de produção: sem ele não há como saber se a máquina roda.
        if (!multiplicadores.Keys.Any(e => MapaWise.Definicao(e.Canal).EhContadorProducao))
            throw new ArgumentException("Marque ao menos um contador de produção (S2, S5 ou S6).", nameof(canais));

        if (tempoDeteccaoParada <= TimeSpan.Zero)
            throw new ArgumentException("Tempo de detecção de parada precisa ser positivo.", nameof(tempoDeteccaoParada));
        if (tempoSemComunicacao <= TimeSpan.Zero)
            throw new ArgumentException("Tempo sem comunicação precisa ser positivo.", nameof(tempoSemComunicacao));

        Multiplicadores = multiplicadores;
        SensoresLidos = sensores;
        Wises = lista.Select(c => c.Wise).ToHashSet();
        TempoDeteccaoParada = tempoDeteccaoParada;
        TempoSemComunicacao = tempoSemComunicacao;
        Regras = MotorRegras.Preparar(regras.Where(r => Wises.Contains(r.Wise)));
    }
}
