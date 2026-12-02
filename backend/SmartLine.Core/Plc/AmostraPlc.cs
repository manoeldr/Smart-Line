namespace SmartLine.Core.Plc;

/// <summary>
/// Uma leitura do PLC já convertida para os dados da tabela (ADR 0012), sem nenhuma regra
/// aplicada. Contrato entre quem lê (S7 ou simulador) e o <see cref="EstadoMaquinaPlc"/>.
/// Dado que a tabela não lê vem nulo.
/// </summary>
public sealed record AmostraPlc
{
    /// <summary>Instante da leitura, em UTC.</summary>
    public required DateTime TimestampUtc { get; init; }

    /// <summary>Valor bruto do status, como veio do PLC.</summary>
    public required long Status { get; init; }

    /// <summary>Contador acumulado de produção, na unidade do PLC (antes do multiplicador).</summary>
    public long? ContadorProducao { get; init; }

    /// <summary>Contador acumulado de refugo, na unidade do PLC.</summary>
    public long? ContadorRefugo { get; init; }

    public long? CodigoFalha { get; init; }
    public double? VelocidadeAtual { get; init; }
    public double? VelocidadeNominal { get; init; }
}
