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
    /// O trecho do DB que cobre todas as linhas da tabela: do menor endereço ao fim do dado
    /// mais distante. Lido de uma vez, situação e contadores vêm do mesmo instante.
    /// </summary>
    public static (int Inicio, int Tamanho) Faixa(TabelaPlc tabela)
    {
        var inicio = tabela.Linhas.Min(l => l.Byte);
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

        var valores = new double[tabela.Linhas.Count];
        for (var i = 0; i < valores.Length; i++)
        {
            var linha = tabela.Linhas[i];
            var posicao = linha.Byte - byteInicial;
            if (posicao < 0 || posicao + linha.Tamanho > bloco.Length)
            {
                throw new ArgumentException(
                    $"O trecho lido (byte {byteInicial}, {bloco.Length} bytes) não alcança \"{linha.Texto}\" no endereço {linha.Endereco}.",
                    nameof(bloco));
            }

            valores[i] = Valor(linha, bloco.Slice(posicao, linha.Tamanho));
        }

        // Entre os sinais de situação ligados, vale o primeiro na ordem da tabela.
        LinhaPlc? situacao = null;
        for (var i = 0; i < valores.Length && situacao is null; i++)
        {
            if (tabela.Linhas[i].EhSituacao && tabela.Linhas[i].Ligado(valores[i]))
                situacao = tabela.Linhas[i];
        }

        double? De(UsoPlc uso)
        {
            for (var i = 0; i < valores.Length; i++)
            {
                if (tabela.Linhas[i].Uso == uso)
                    return valores[i];
            }

            return null;
        }

        return new AmostraPlc
        {
            TimestampUtc = timestampUtc,
            Situacao = situacao,
            // Inteiros de até 32 bits cabem exatos num double: a conversão de volta não perde nada.
            ContadorProducao = (long?)De(UsoPlc.Producao),
            ContadorRefugo = (long?)De(UsoPlc.Refugo),
            CodigoFalha = (long?)De(UsoPlc.CodigoFalha),
            VelocidadeAtual = De(UsoPlc.VelocidadeAtual),
            VelocidadeNominal = De(UsoPlc.VelocidadeNominal),
            Valores = valores
        };
    }

    // Cada ramo já sai como double: sem isso o C# unificaria os ramos em float (por causa do
    // Real) e um UDInt acima de 16.777.216 perderia as unidades.
    private static double Valor(LinhaPlc linha, ReadOnlySpan<byte> bytes) => linha.Tipo switch
    {
        TipoDadoPlc.Bool => (double)((bytes[0] >> linha.Bit!.Value) & 1),
        TipoDadoPlc.Int => (double)BinaryPrimitives.ReadInt16BigEndian(bytes),
        TipoDadoPlc.Word => (double)BinaryPrimitives.ReadUInt16BigEndian(bytes),
        TipoDadoPlc.DInt => (double)BinaryPrimitives.ReadInt32BigEndian(bytes),
        TipoDadoPlc.UDInt => (double)BinaryPrimitives.ReadUInt32BigEndian(bytes),
        TipoDadoPlc.Real => (double)BinaryPrimitives.ReadSingleBigEndian(bytes),
        _ => throw new ArgumentException($"Tipo de dado não reconhecido em \"{linha.Texto}\": {linha.Tipo}.", nameof(linha))
    };
}
