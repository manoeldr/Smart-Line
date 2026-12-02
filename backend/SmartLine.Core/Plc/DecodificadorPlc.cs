using System.Buffers.Binary;

namespace SmartLine.Core.Plc;

/// <summary>
/// Transforma os bytes lidos do DB nos dados da tabela de PLC. Puro: não fala com PLC nenhum.
///
/// O PLC Siemens guarda os números em <b>big-endian</b>. Ler ao contrário não dá erro — só
/// devolve número absurdo (1 vira 16.777.216) —, por isso a leitura é sempre explícita.
/// </summary>
public static class DecodificadorPlc
{
    /// <summary>
    /// O trecho do DB que cobre todos os dados da tabela: do menor endereço ao fim do dado
    /// mais distante. Lido de uma vez, status e contadores vêm do mesmo instante.
    /// </summary>
    public static (int Inicio, int Tamanho) Faixa(TabelaPlc tabela)
    {
        var inicio = tabela.Pontos.Min(p => p.Byte);
        return (inicio, tabela.BytesNecessarios - inicio);
    }

    /// <summary>Monta a leitura a partir do trecho do DB.</summary>
    /// <param name="bloco">Bytes lidos a partir de <paramref name="byteInicial"/>.</param>
    /// <param name="byteInicial">Endereço, no DB, do primeiro byte de <paramref name="bloco"/> (ver <see cref="Faixa"/>).</param>
    /// <exception cref="ArgumentException">Bloco menor que o necessário, ou instante fora de UTC.</exception>
    public static AmostraPlc Decodificar(TabelaPlc tabela, ReadOnlySpan<byte> bloco, int byteInicial, DateTime timestampUtc)
    {
        if (timestampUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("Instante da leitura precisa estar em UTC.", nameof(timestampUtc));

        foreach (var ponto in tabela.Pontos)
        {
            var posicao = ponto.Byte - byteInicial;
            if (posicao < 0 || posicao + ponto.Tamanho > bloco.Length)
            {
                throw new ArgumentException(
                    $"O trecho lido (byte {byteInicial}, {bloco.Length} bytes) não alcança o dado {ponto.Dado} no byte {ponto.Byte}.",
                    nameof(bloco));
            }
        }

        return new AmostraPlc
        {
            TimestampUtc = timestampUtc,
            Status = Inteiro(tabela.Ponto(DadoPlc.Status)!, bloco, byteInicial),
            ContadorProducao = InteiroOuNulo(tabela, DadoPlc.ContadorProducao, bloco, byteInicial),
            ContadorRefugo = InteiroOuNulo(tabela, DadoPlc.ContadorRefugo, bloco, byteInicial),
            CodigoFalha = InteiroOuNulo(tabela, DadoPlc.CodigoFalha, bloco, byteInicial),
            VelocidadeAtual = NumeroOuNulo(tabela, DadoPlc.VelocidadeAtual, bloco, byteInicial),
            VelocidadeNominal = NumeroOuNulo(tabela, DadoPlc.VelocidadeNominal, bloco, byteInicial)
        };
    }

    private static long? InteiroOuNulo(TabelaPlc tabela, DadoPlc dado, ReadOnlySpan<byte> bloco, int byteInicial) =>
        tabela.Ponto(dado) is { } ponto ? Inteiro(ponto, bloco, byteInicial) : null;

    private static double? NumeroOuNulo(TabelaPlc tabela, DadoPlc dado, ReadOnlySpan<byte> bloco, int byteInicial) =>
        tabela.Ponto(dado) is { } ponto ? Numero(ponto, bloco, byteInicial) : null;

    /// <summary>Valor inteiro de um dado (status, contadores, código de falha). A tabela não deixa esses dados serem Real.</summary>
    private static long Inteiro(PontoPlc ponto, ReadOnlySpan<byte> bloco, int byteInicial)
    {
        var bytes = bloco.Slice(ponto.Byte - byteInicial, ponto.Tamanho);
        return ponto.Tipo switch
        {
            TipoDadoPlc.Bool => (long)((bytes[0] >> ponto.Bit!.Value) & 1),
            TipoDadoPlc.Int => BinaryPrimitives.ReadInt16BigEndian(bytes),
            TipoDadoPlc.Word => BinaryPrimitives.ReadUInt16BigEndian(bytes),
            TipoDadoPlc.DInt => BinaryPrimitives.ReadInt32BigEndian(bytes),
            TipoDadoPlc.UDInt => BinaryPrimitives.ReadUInt32BigEndian(bytes),
            _ => throw new ArgumentException($"{ponto.Dado} não pode ser {ponto.Tipo}.", nameof(ponto))
        };
    }

    /// <summary>Valor de um dado que aceita casas decimais (velocidades): Real ou qualquer inteiro.</summary>
    private static double Numero(PontoPlc ponto, ReadOnlySpan<byte> bloco, int byteInicial) =>
        ponto.Tipo == TipoDadoPlc.Real
            ? (double)BinaryPrimitives.ReadSingleBigEndian(bloco.Slice(ponto.Byte - byteInicial, ponto.Tamanho))
            : Inteiro(ponto, bloco, byteInicial);
}
