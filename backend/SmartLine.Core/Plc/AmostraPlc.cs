namespace SmartLine.Core.Plc;

/// <summary>O valor lido de um campo extra, já com o campo de coleta da máquina em que é gravado.</summary>
public readonly record struct LeituraExtraPlc(Guid CampoMaquinaId, decimal Valor);

/// <summary>
/// Uma leitura do PLC já convertida pela tabela de PLC da medição (ADR 0012): os valores de
/// cada linha e, a partir deles, o que o coletor usa. Contrato entre quem lê (S7 ou simulador)
/// e o <see cref="EstadoMaquinaPlc"/>. O que a tabela não tem vem nulo.
/// </summary>
public sealed record AmostraPlc
{
    /// <summary>Instante da leitura, em UTC.</summary>
    public required DateTime TimestampUtc { get; init; }

    /// <summary>
    /// O sinal de situação ligado nesta leitura: o que está mais acima na tabela, se houver
    /// mais de um. Nulo = nenhum ligado (ex.: PLC recém-ligado); o coletor mantém a situação anterior.
    /// </summary>
    public LinhaPlc? Situacao { get; init; }

    /// <summary>Contador acumulado de produção, na unidade do PLC (antes do multiplicador).</summary>
    public long? ContadorProducao { get; init; }

    /// <summary>Contador acumulado de refugo, na unidade do PLC.</summary>
    public long? ContadorRefugo { get; init; }

    public long? CodigoFalha { get; init; }
    public double? VelocidadeAtual { get; init; }
    public double? VelocidadeNominal { get; init; }

    /// <summary>
    /// O valor lido de cada linha da tabela, na ordem dela (Bool: 0 ou 1; sinal lido de um
    /// número: o número que está no endereço, igual ou não ao valor da linha). É daqui que saem os
    /// campos extras e o que o "testar leitura" mostra. Vazio em leituras montadas à mão nos testes.
    /// </summary>
    public IReadOnlyList<double> Valores { get; init; } = [];
}
