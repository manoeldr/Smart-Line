namespace SmartLine.Core.Iot;

/// <summary>
/// Canais do WISE-4051. <c>Sn</c> corresponde à entrada física <c>I(n-1)</c>.
/// </summary>
public enum CanalWise
{
    S1 = 1,
    S2 = 2,
    S3 = 3,
    S4 = 4,
    S5 = 5,
    S6 = 6,
    S7 = 7,
    S8 = 8
}

/// <summary>
/// Uma entrada da máquina: o canal de UM dos WISE dedicados a ela (03/11: uma máquina pode ter
/// até <see cref="Maximo"/> WISE, todos com o mesmo mapa S1..S8 — mesmas funções em pontos
/// diferentes da máquina). Com um WISE só, é sempre o número 1.
/// </summary>
public readonly record struct EntradaWise(int Wise, CanalWise Canal)
{
    /// <summary>Quantos WISE uma máquina pode ter.</summary>
    public const int Maximo = 4;

    /// <summary>Número válido de WISE (1..<see cref="Maximo"/>)?</summary>
    public static bool NumeroValido(int wise) => wise >= 1 && wise <= Maximo;

    /// <exception cref="ArgumentOutOfRangeException">Número fora de 1..<see cref="Maximo"/>.</exception>
    public static EntradaWise De(CanalWise canal, int wise = 1) =>
        NumeroValido(wise)
            ? new EntradaWise(wise, canal)
            : throw new ArgumentOutOfRangeException(nameof(wise), wise, $"Número do WISE precisa estar entre 1 e {Maximo}.");

    /// <summary>"S8" com um WISE só; "WISE 2 · S8" nos demais.</summary>
    public string Rotulo(int quantidadeWise) => quantidadeWise > 1 ? $"WISE {Wise} · {Canal}" : Canal.ToString();

    public override string ToString() => $"W{Wise}.{Canal}";
}

/// <summary>Como o canal é lido.</summary>
public enum TipoCanal
{
    /// <summary>Conta pulsos (filtro de 2 ms no WISE, publicação periódica).</summary>
    Contador,

    /// <summary>Presença de produto (filtro de 10 s e C.O.S. no WISE).</summary>
    Estado
}

/// <summary>O que o sensor ligado ao canal representa na máquina.</summary>
public enum FuncaoCanal
{
    AcumuloMinimoEntrada,
    ContadorProducao,
    ContadorRejeito,
    AcumuloSaida,
    AcumuloSaidaGarrafas,
    FaltaGarrafasEntrada
}

/// <summary>Definição fixa de um canal.</summary>
/// <param name="NivelAlarme">
/// Valor bruto em que o sensor de estado conta como "ativo"; nulo nos contadores.
/// Desde 19/10/2026 é 1 em todos os sensores: o sistema não tem polaridade fixa
/// por canal. Se a falha acontece com o sensor ativo ou com ele normal é a
/// <b>regra de classificação</b> da máquina que diz ("Sensor ativo" / "Sensor normal").
/// </param>
public sealed record DefinicaoCanal(
    CanalWise Canal,
    TipoCanal Tipo,
    FuncaoCanal Funcao,
    string Descricao,
    bool? NivelAlarme)
{
    /// <summary>Índice da entrada física no WISE (I0 a I7).</summary>
    public int Entrada => (int)Canal - 1;

    /// <summary>Canal de contador de produção (S2, S5 ou S6).</summary>
    public bool EhContadorProducao => Funcao == FuncaoCanal.ContadorProducao;

    /// <summary>O sensor está ativo (entrada em 1)? O nome é histórico: "alarme" aqui é só "ativo".</summary>
    /// <exception cref="InvalidOperationException">Canal é contador, não tem estado.</exception>
    public bool EstaEmAlarme(bool valorBruto) => NivelAlarme is { } nivel
        ? valorBruto == nivel
        : throw new InvalidOperationException($"{Canal} é contador e não tem nível de alarme.");
}

/// <summary>
/// Mapa de entradas, igual em todos os WISE instalados. Por isso é constante
/// no código e não cadastro: trocar a ligação de um sensor exige trocar em
/// todos os dispositivos, o que é uma mudança de versão, não de configuração.
/// </summary>
public static class MapaWise
{
    /// <summary>Os 8 canais, em ordem (índice 0 = S1).</summary>
    public static IReadOnlyList<DefinicaoCanal> Canais { get; } =
    [
        new(CanalWise.S1, TipoCanal.Estado,   FuncaoCanal.AcumuloMinimoEntrada, "Acúmulo mínimo na entrada",           NivelAlarme: true),
        new(CanalWise.S2, TipoCanal.Contador, FuncaoCanal.ContadorProducao,     "Contador de produção (entrada 1)",    NivelAlarme: null),
        new(CanalWise.S3, TipoCanal.Contador, FuncaoCanal.ContadorRejeito,      "Contador de refugo",                  NivelAlarme: null),
        new(CanalWise.S4, TipoCanal.Estado,   FuncaoCanal.AcumuloSaida,         "Acúmulo na saída (caixas/pallets)",   NivelAlarme: true),
        new(CanalWise.S5, TipoCanal.Contador, FuncaoCanal.ContadorProducao,     "Contador de produção (entrada 2)",    NivelAlarme: null),
        new(CanalWise.S6, TipoCanal.Contador, FuncaoCanal.ContadorProducao,     "Contador de produção (entrada 3)",    NivelAlarme: null),
        new(CanalWise.S7, TipoCanal.Estado,   FuncaoCanal.AcumuloSaidaGarrafas, "Acúmulo na saída de garrafas",        NivelAlarme: true),
        new(CanalWise.S8, TipoCanal.Estado,   FuncaoCanal.FaltaGarrafasEntrada, "Falta de garrafas na entrada",        NivelAlarme: true),
    ];

    /// <summary>Definição de um canal.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Valor fora de S1..S8.</exception>
    public static DefinicaoCanal Definicao(CanalWise canal) =>
        Enum.IsDefined(canal)
            ? Canais[(int)canal - 1]
            : throw new ArgumentOutOfRangeException(nameof(canal), canal, "Canal inexistente no WISE-4051.");
}
