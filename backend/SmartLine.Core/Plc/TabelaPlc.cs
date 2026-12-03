using SmartLine.Core.Enums;

namespace SmartLine.Core.Plc;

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

/// <summary>
/// O que o sistema faz com uma linha da tabela de PLC ("usar como").
/// Gravado como int: novos valores sempre no fim.
/// </summary>
public enum UsoPlc
{
    /// <summary>Sinal de situação: a máquina está produzindo.</summary>
    /// <remarks>
    /// Um sinal de situação pode ser um Bool (ligado = bit em 1) ou um número que o PLC muda
    /// conforme a situação (ligado = igual ao <see cref="LinhaPlc.Valor"/> da linha).
    /// </remarks>
    Rodando,

    /// <summary>Sinal de situação: parada da própria máquina.</summary>
    ParadaInterna,

    /// <summary>Sinal de situação: parada por causa da linha (falta ou acúmulo).</summary>
    ParadaExterna,

    /// <summary>Sinal de situação: parada programada.</summary>
    ParadaProgramada,

    /// <summary>Contador acumulado de produção.</summary>
    Producao,

    /// <summary>Contador acumulado de refugo.</summary>
    Refugo,
    VelocidadeAtual,
    VelocidadeNominal,

    /// <summary>Detalhe da parada; não classifica.</summary>
    CodigoFalha,

    /// <summary>Campo extra de coleta (água, soda, CO2, energia…): só é gravado e mostrado.</summary>
    SoMostrar
}

/// <summary>
/// Uma linha da tabela de PLC: um dado que o PLC informa, com o texto que o usuário deu,
/// onde ele está dentro do DB e o que o sistema faz com ele.
/// </summary>
/// <param name="Texto">Nome do dado, livre. Nas paradas vira o motivo de parada (até 28 caracteres).</param>
/// <param name="Obrigatorio">
/// Sempre coletado. Falso = escolhe-se ao iniciar cada medição; só tem efeito nos campos
/// extras (ver <see cref="Opcional"/>).
/// </param>
/// <param name="Byte">Endereço: o byte dentro do DB.</param>
/// <param name="Bit">Só para <see cref="TipoDadoPlc.Bool"/>: bit de 0 a 7 dentro do byte.</param>
/// <param name="Uso">Nulo = ainda não definido. A tabela pode ser guardada assim, mas não inicia medição.</param>
/// <param name="Valor">
/// Só para sinal de situação lido de um número (não Bool): o sinal está ligado quando o dado
/// no endereço é igual a este valor. Ex.: o estado do bloco Weihenstephan é um UDInt em que
/// 128 = operando e 8 = falta de produto.
/// </param>
public sealed record LinhaPlc(
    string Texto,
    bool Obrigatorio,
    TipoDadoPlc Tipo,
    int Byte,
    int? Bit = null,
    UsoPlc? Uso = null,
    long? Valor = null)
{
    /// <summary>
    /// Para um sinal de situação: está ligado com este valor lido? Bool liga com o bit em 1;
    /// número liga quando é igual ao <see cref="Valor"/>.
    /// </summary>
    public bool Ligado(double lido) => Tipo == TipoDadoPlc.Bool ? lido != 0 : Valor is { } valor && lido == valor;

    /// <summary>Bytes ocupados no DB.</summary>
    public int Tamanho => Tipo switch
    {
        TipoDadoPlc.Bool => 1,
        TipoDadoPlc.Int or TipoDadoPlc.Word => 2,
        _ => 4
    };

    /// <summary>Sinal de situação da máquina (rodando ou algum tipo de parada).</summary>
    public bool EhSituacao => Uso is UsoPlc.Rodando or UsoPlc.ParadaInterna or UsoPlc.ParadaExterna or UsoPlc.ParadaProgramada;

    /// <summary>Tipo da parada no OEE; nulo quando a linha não é um sinal de parada.</summary>
    public TipoParada? TipoParada => Uso switch
    {
        UsoPlc.ParadaInterna => SmartLine.Core.Enums.TipoParada.Interna,
        UsoPlc.ParadaExterna => SmartLine.Core.Enums.TipoParada.Externa,
        UsoPlc.ParadaProgramada => SmartLine.Core.Enums.TipoParada.Planejada,
        _ => null
    };

    /// <summary>
    /// Pode ficar de fora de uma medição: só os campos extras não obrigatórios. O que entra no
    /// cálculo (situação, produção, velocidades) é sempre coletado, marcado ou não.
    /// </summary>
    public bool Opcional => !Obrigatorio && Uso == UsoPlc.SoMostrar;

    /// <summary>Endereço como na tela e no TIA Portal, o offset byte.bit: "52.0", ou "20.3" num Bool.</summary>
    public string Endereco => $"{Byte}.{Bit ?? 0}";
}

/// <summary>
/// Tabela de PLC: o DB e a lista dos dados que o Modo Automático lê de uma família de máquinas.
/// Uma lista só, de linhas livres. Cadastrada em Configurações; validada na construção e
/// imutável depois (ADR 0012).
/// </summary>
public sealed class TabelaPlc
{
    /// <summary>Tamanho máximo do texto de uma linha: o mesmo do motivo de parada.</summary>
    public const int TamanhoMaximoTexto = 28;

    /// <summary>Usos que só podem aparecer em uma linha da tabela.</summary>
    private static readonly UsoPlc[] UsosUnicos =
        [UsoPlc.Producao, UsoPlc.Refugo, UsoPlc.VelocidadeAtual, UsoPlc.VelocidadeNominal, UsoPlc.CodigoFalha];

    public string Nome { get; }

    /// <summary>DB onde os dados estão. Ao iniciar a medição vem preenchido com este número, ajustável.</summary>
    public int NumeroDb { get; }

    /// <summary>
    /// As linhas, na ordem informada. Entre os sinais de situação a ordem é a prioridade: com
    /// mais de um ligado, vale o que está mais acima.
    /// </summary>
    public IReadOnlyList<LinhaPlc> Linhas { get; }

    /// <exception cref="ArgumentException">Tabela inválida; a mensagem diz o que corrigir.</exception>
    public TabelaPlc(string nome, int numeroDb, IEnumerable<LinhaPlc> linhas)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new ArgumentException("Informe o nome da tabela.", nameof(nome));
        if (numeroDb < 1)
            throw new ArgumentException("Informe o número do DB (1 ou mais).", nameof(numeroDb));

        var lista = linhas.Select(l => l with { Texto = (l.Texto ?? "").Trim() }).ToList();
        Validar(lista);

        Nome = nome.Trim();
        NumeroDb = numeroDb;
        Linhas = lista;
    }

    /// <summary>A linha com este uso (para os usos que só aparecem uma vez), ou nulo se a tabela não tem.</summary>
    public LinhaPlc? Linha(UsoPlc uso) => Linhas.FirstOrDefault(l => l.Uso == uso);

    /// <summary>Verdadeiro quando a tabela tem alguma linha com este uso.</summary>
    public bool Le(UsoPlc uso) => Linha(uso) is not null;

    /// <summary>Linhas que ainda não têm "usar como". Enquanto houver alguma, a tabela não inicia medição.</summary>
    public IReadOnlyList<LinhaPlc> LinhasSemUso => Linhas.Where(l => l.Uso is null).ToList();

    /// <summary>Quantos bytes do DB a tabela alcança (maior endereço + tamanho).</summary>
    public int BytesNecessarios => Linhas.Max(l => l.Byte + l.Tamanho);

    /// <summary>
    /// A tabela como vai ser usada numa medição: sem os campos extras opcionais que não foram
    /// escolhidos.
    /// </summary>
    /// <param name="opcionaisEscolhidas">Textos das linhas opcionais a coletar (sem diferenciar maiúsculas).</param>
    /// <exception cref="ArgumentException">Texto que não é de nenhuma linha opcional da tabela.</exception>
    public TabelaPlc ParaMedicao(IEnumerable<string>? opcionaisEscolhidas)
    {
        var escolhidas = new HashSet<string>((opcionaisEscolhidas ?? []).Select(t => (t ?? "").Trim()), StringComparer.OrdinalIgnoreCase);

        var desconhecida = escolhidas.FirstOrDefault(t => !Linhas.Any(l => l.Opcional && Mesmo(l.Texto, t)));
        if (desconhecida is not null)
            throw new ArgumentException($"\"{desconhecida}\" não é um campo opcional da tabela \"{Nome}\".", nameof(opcionaisEscolhidas));

        return new TabelaPlc(Nome, NumeroDb, Linhas.Where(l => !l.Opcional || escolhidas.Contains(l.Texto)));
    }

    private static bool Mesmo(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static void Validar(List<LinhaPlc> linhas)
    {
        if (linhas.Count == 0)
            throw new ArgumentException("A tabela precisa de pelo menos uma linha.", nameof(linhas));

        foreach (var l in linhas)
        {
            if (l.Texto.Length == 0)
                throw new ArgumentException($"A linha do endereço {l.Endereco} está sem texto.", nameof(linhas));
            if (l.Texto.Length > TamanhoMaximoTexto)
                throw new ArgumentException($"O texto \"{l.Texto}\" passa de {TamanhoMaximoTexto} caracteres.", nameof(linhas));
            if (l.Byte < 0)
                throw new ArgumentException($"O endereço de \"{l.Texto}\" não pode ser negativo.", nameof(linhas));

            if (l.Tipo == TipoDadoPlc.Bool)
            {
                if (l.Bit is not (>= 0 and <= 7))
                    throw new ArgumentException($"\"{l.Texto}\" é Bool: informe o offset byte.bit, como 20.3 (bit de 0 a 7).", nameof(linhas));
            }
            else if (l.Bit is not null)
            {
                throw new ArgumentException($"\"{l.Texto}\" não é Bool: o offset termina em .0, sem bit.", nameof(linhas));
            }

            if (l.EhSituacao && l.Tipo == TipoDadoPlc.Real)
                throw new ArgumentException($"\"{l.Texto}\" é um sinal de situação (rodando ou parada): o tipo precisa ser Bool ou inteiro, não Real.", nameof(linhas));
            if (l.EhSituacao && l.Tipo != TipoDadoPlc.Bool && l.Valor is null)
                throw new ArgumentException($"\"{l.Texto}\" é um sinal de situação lido de um número: informe o valor que ele tem nessa situação.", nameof(linhas));
            if (l.Valor is not null && (l.Tipo is TipoDadoPlc.Bool or TipoDadoPlc.Real || l.Uso is not null && !l.EhSituacao))
                throw new ArgumentException($"\"{l.Texto}\" não usa valor: ele é só para sinal de situação (rodando ou parada) lido de um número inteiro.", nameof(linhas));
            if (l.Uso is UsoPlc.Producao or UsoPlc.Refugo && l.Tipo is TipoDadoPlc.Bool or TipoDadoPlc.Real)
                throw new ArgumentException($"\"{l.Texto}\" é um contador: o tipo precisa ser inteiro (Int, DInt, Word ou UDInt).", nameof(linhas));
            if (l.Uso == UsoPlc.CodigoFalha && l.Tipo == TipoDadoPlc.Real)
                throw new ArgumentException($"\"{l.Texto}\" é o código de falha: o tipo não pode ser Real.", nameof(linhas));
            if (l.Uso is UsoPlc.VelocidadeAtual or UsoPlc.VelocidadeNominal && l.Tipo == TipoDadoPlc.Bool)
                throw new ArgumentException($"\"{l.Texto}\" é uma velocidade: o tipo não pode ser Bool.", nameof(linhas));
        }

        var textoRepetido = linhas.GroupBy(l => l.Texto, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (textoRepetido is not null)
            throw new ArgumentException($"O texto \"{textoRepetido.Key}\" aparece em mais de uma linha.", nameof(linhas));

        // Dois sinais no mesmo endereço e com o mesmo valor ligariam sempre juntos: o de baixo nunca valeria.
        var sinalRepetido = linhas
            .Where(l => l.EhSituacao)
            .GroupBy(l => (l.Byte, l.Bit, l.Valor))
            .FirstOrDefault(g => g.Count() > 1);
        if (sinalRepetido is not null)
        {
            var (a, b) = (sinalRepetido.First(), sinalRepetido.Skip(1).First());
            throw new ArgumentException($"\"{a.Texto}\" e \"{b.Texto}\" são o mesmo sinal: mesmo endereço e mesmo valor.", nameof(linhas));
        }

        foreach (var uso in UsosUnicos)
        {
            var comEsteUso = linhas.Where(l => l.Uso == uso).ToList();
            if (comEsteUso.Count > 1)
                throw new ArgumentException($"\"{comEsteUso[0].Texto}\" e \"{comEsteUso[1].Texto}\" têm o mesmo \"usar como\": só uma linha pode ter esse uso.", nameof(linhas));
        }

        if (linhas.All(l => l.Uso != UsoPlc.Rodando))
            throw new ArgumentException("Pelo menos uma linha precisa ser usada como Rodando.", nameof(linhas));
    }
}
