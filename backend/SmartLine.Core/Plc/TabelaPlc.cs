using SmartLine.Core.Enums;

namespace SmartLine.Core.Plc;

/// <summary>Dados que o sistema sabe ler de um PLC. Gravado como int: novos valores sempre no fim.</summary>
public enum DadoPlc
{
    /// <summary>Situação da máquina (rodando, parada por quê). O único obrigatório.</summary>
    Status,
    ContadorProducao,
    ContadorRefugo,
    CodigoFalha,
    VelocidadeAtual,
    VelocidadeNominal
}

/// <summary>Tipo de dado no PLC (nomes do TIA Portal). Gravado como int: novos valores sempre no fim.</summary>
public enum TipoDadoPlc
{
    Bool,
    Int,
    DInt,
    Word,
    UDInt,
    Real
}

/// <summary>Como o valor de status é comparado com as linhas da tabela.</summary>
public enum LeituraStatusPlc
{
    /// <summary>Cada linha é um bit (1, 2, 4, 8…): vale a primeira linha, na ordem da tabela, cujo bit está ligado.</summary>
    PorBit,

    /// <summary>Cada linha é um valor inteiro (1, 2, 3…): vale a linha de valor igual.</summary>
    PorValor
}

/// <summary>Como um status conta para o OEE.</summary>
public enum ContaComoPlc
{
    Rodando,
    ParadaInterna,
    ParadaExterna,
    ParadaProgramada
}

/// <summary>Uma linha da lista de dados: o que ler e onde, dentro do DB informado ao iniciar a medição.</summary>
/// <param name="Byte">Endereço do dado: byte dentro do DB.</param>
/// <param name="Bit">Só para <see cref="TipoDadoPlc.Bool"/>: bit de 0 a 7 dentro do byte.</param>
public sealed record PontoPlc(DadoPlc Dado, TipoDadoPlc Tipo, int Byte, int? Bit = null)
{
    /// <summary>Bytes ocupados no DB.</summary>
    public int Tamanho => Tipo switch
    {
        TipoDadoPlc.Bool => 1,
        TipoDadoPlc.Int or TipoDadoPlc.Word => 2,
        _ => 4
    };
}

/// <summary>Uma linha da lista de status: o texto de um sinal do PLC e como ele conta.</summary>
/// <param name="Valor">Valor (ou bit) que o PLC manda.</param>
/// <param name="Texto">Texto na tela; vira o motivo de parada (até 28 caracteres).</param>
/// <param name="ContaComo">
/// Nulo = ainda não definido pelo usuário. A tabela pode ser guardada assim, mas não serve
/// para iniciar uma medição (ver <see cref="TabelaPlc.StatusSemClassificacao"/>).
/// </param>
public sealed record StatusPlc(long Valor, string Texto, ContaComoPlc? ContaComo)
{
    /// <summary>Tipo da parada no OEE. Nulo quando o status é rodando ou ainda não foi definido.</summary>
    public TipoParada? TipoParada => ContaComo switch
    {
        ContaComoPlc.ParadaInterna => Enums.TipoParada.Interna,
        ContaComoPlc.ParadaExterna => Enums.TipoParada.Externa,
        ContaComoPlc.ParadaProgramada => Enums.TipoParada.Planejada,
        _ => null
    };
}

/// <summary>
/// Tabela de PLC: o que ler (dados) e como interpretar o status de uma família de máquinas.
/// Cadastrada em Configurações; validada na construção e imutável depois (ADR 0012).
/// </summary>
public sealed class TabelaPlc
{
    /// <summary>Tamanho máximo do texto de um status: o mesmo do motivo de parada.</summary>
    public const int TamanhoMaximoTexto = 28;

    public string Nome { get; }
    public LeituraStatusPlc LeituraStatus { get; }

    /// <summary>Dados lidos, na ordem informada.</summary>
    public IReadOnlyList<PontoPlc> Pontos { get; }

    /// <summary>Status, na ordem informada. Na leitura por bit a ordem é a prioridade.</summary>
    public IReadOnlyList<StatusPlc> Status { get; }

    /// <exception cref="ArgumentException">Tabela inválida; a mensagem diz o que corrigir.</exception>
    public TabelaPlc(string nome, LeituraStatusPlc leituraStatus, IEnumerable<PontoPlc> pontos, IEnumerable<StatusPlc> status)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new ArgumentException("Informe o nome da tabela.", nameof(nome));

        var listaPontos = pontos.ToList();
        var listaStatus = status.Select(s => s with { Texto = (s.Texto ?? "").Trim() }).ToList();

        ValidarPontos(listaPontos);
        ValidarStatus(listaStatus, leituraStatus);

        Nome = nome.Trim();
        LeituraStatus = leituraStatus;
        Pontos = listaPontos;
        Status = listaStatus;
    }

    /// <summary>Onde está um dado, ou nulo se a tabela não o lê.</summary>
    public PontoPlc? Ponto(DadoPlc dado) => Pontos.FirstOrDefault(p => p.Dado == dado);

    /// <summary>Verdadeiro quando a tabela lê o dado.</summary>
    public bool Le(DadoPlc dado) => Ponto(dado) is not null;

    /// <summary>Status que ainda não têm "conta como". Enquanto houver algum, a tabela não inicia medição.</summary>
    public IReadOnlyList<StatusPlc> StatusSemClassificacao => Status.Where(s => s.ContaComo is null).ToList();

    /// <summary>Quantos bytes do DB a tabela alcança (maior endereço + tamanho).</summary>
    public int BytesNecessarios => Pontos.Max(p => p.Byte + p.Tamanho);

    private static void ValidarPontos(List<PontoPlc> pontos)
    {
        if (pontos.All(p => p.Dado != DadoPlc.Status))
            throw new ArgumentException("A tabela precisa do dado Status.", nameof(pontos));

        var repetido = pontos.GroupBy(p => p.Dado).FirstOrDefault(g => g.Count() > 1);
        if (repetido is not null)
            throw new ArgumentException($"O dado {repetido.Key} aparece mais de uma vez.", nameof(pontos));

        foreach (var p in pontos)
        {
            if (p.Byte < 0)
                throw new ArgumentException($"Endereço de {p.Dado} não pode ser negativo.", nameof(pontos));

            if (p.Tipo == TipoDadoPlc.Bool)
            {
                if (p.Bit is not (>= 0 and <= 7))
                    throw new ArgumentException($"{p.Dado} é Bool: informe o bit, de 0 a 7.", nameof(pontos));
            }
            else if (p.Bit is not null)
            {
                throw new ArgumentException($"{p.Dado} não é Bool: o endereço não tem bit.", nameof(pontos));
            }

            var ehVelocidade = p.Dado is DadoPlc.VelocidadeAtual or DadoPlc.VelocidadeNominal;
            if (ehVelocidade && p.Tipo == TipoDadoPlc.Bool)
                throw new ArgumentException($"{p.Dado} não pode ser Bool.", nameof(pontos));
            if (!ehVelocidade && p.Tipo == TipoDadoPlc.Real)
                throw new ArgumentException($"{p.Dado} precisa ser um tipo inteiro, não Real.", nameof(pontos));

            var ehContador = p.Dado is DadoPlc.ContadorProducao or DadoPlc.ContadorRefugo;
            if (ehContador && p.Tipo == TipoDadoPlc.Bool)
                throw new ArgumentException($"{p.Dado} não pode ser Bool.", nameof(pontos));
        }
    }

    private static void ValidarStatus(List<StatusPlc> status, LeituraStatusPlc leitura)
    {
        if (status.Count == 0)
            throw new ArgumentException("A tabela precisa de pelo menos um status.", nameof(status));

        foreach (var s in status)
        {
            if (s.Texto.Length == 0)
                throw new ArgumentException($"O status de valor {s.Valor} está sem texto.", nameof(status));
            if (s.Texto.Length > TamanhoMaximoTexto)
                throw new ArgumentException($"O texto \"{s.Texto}\" passa de {TamanhoMaximoTexto} caracteres.", nameof(status));
            if (s.Valor < 0)
                throw new ArgumentException($"O valor de \"{s.Texto}\" não pode ser negativo.", nameof(status));
            if (leitura == LeituraStatusPlc.PorBit && s.Valor == 0)
                throw new ArgumentException($"Na leitura por bit, \"{s.Texto}\" não pode ter valor 0.", nameof(status));
        }

        var valorRepetido = status.GroupBy(s => s.Valor).FirstOrDefault(g => g.Count() > 1);
        if (valorRepetido is not null)
            throw new ArgumentException($"O valor {valorRepetido.Key} aparece em mais de um status.", nameof(status));

        var textoRepetido = status.GroupBy(s => s.Texto, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (textoRepetido is not null)
            throw new ArgumentException($"O texto \"{textoRepetido.Key}\" aparece em mais de um status.", nameof(status));

        if (status.All(s => s.ContaComo != ContaComoPlc.Rodando))
            throw new ArgumentException("Pelo menos um status precisa contar como Rodando.", nameof(status));
    }
}
