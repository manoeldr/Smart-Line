using System.Buffers.Binary;

namespace SmartLine.Core.Plc;

/// <summary>
/// Escreve um valor nos bytes do DB, no endereço e no tipo de uma linha da tabela de PLC. É o
/// inverso do <see cref="DecodificadorPlc"/> e existe para o simulador de PLC montar o DB como
/// um PLC de verdade faria (big-endian). Puro: não fala com PLC nenhum.
/// </summary>
public static class CodificadorPlc
{
    /// <param name="bloco">Bytes do DB a partir de <paramref name="byteInicial"/>.</param>
    /// <param name="valor">Bool: diferente de zero liga o bit. Inteiros: arredondado para o inteiro mais próximo.</param>
    /// <exception cref="ArgumentException">O bloco não alcança a linha, ou o valor não cabe no tipo dela.</exception>
    public static void Escrever(Span<byte> bloco, int byteInicial, LinhaPlc linha, double valor)
    {
        var posicao = linha.Byte - byteInicial;
        if (posicao < 0 || posicao + linha.Tamanho > bloco.Length)
        {
            throw new ArgumentException(
                $"O bloco (byte {byteInicial}, {bloco.Length} bytes) não alcança \"{linha.Texto}\" no endereço {linha.Endereco}.",
                nameof(bloco));
        }

        var bytes = bloco.Slice(posicao, linha.Tamanho);
        switch (linha.Tipo)
        {
            case TipoDadoPlc.Bool:
                // Só o bit da linha muda: os outros sinais do mesmo byte ficam como estão.
                var mascara = (byte)(1 << linha.Bit!.Value);
                bytes[0] = valor != 0 ? (byte)(bytes[0] | mascara) : (byte)(bytes[0] & ~mascara);
                break;
            case TipoDadoPlc.Int:
                BinaryPrimitives.WriteInt16BigEndian(bytes, (short)Inteiro(linha, valor, short.MinValue, short.MaxValue));
                break;
            case TipoDadoPlc.Word:
                BinaryPrimitives.WriteUInt16BigEndian(bytes, (ushort)Inteiro(linha, valor, ushort.MinValue, ushort.MaxValue));
                break;
            case TipoDadoPlc.DInt:
                BinaryPrimitives.WriteInt32BigEndian(bytes, (int)Inteiro(linha, valor, int.MinValue, int.MaxValue));
                break;
            case TipoDadoPlc.UDInt:
                BinaryPrimitives.WriteUInt32BigEndian(bytes, (uint)Inteiro(linha, valor, uint.MinValue, uint.MaxValue));
                break;
            case TipoDadoPlc.Real:
                BinaryPrimitives.WriteSingleBigEndian(bytes, (float)valor);
                break;
            default:
                throw new ArgumentException($"Tipo de dado não reconhecido em \"{linha.Texto}\": {linha.Tipo}.", nameof(linha));
        }
    }

    private static long Inteiro(LinhaPlc linha, double valor, long minimo, long maximo)
    {
        var arredondado = Math.Round(valor);
        if (double.IsNaN(arredondado) || arredondado < minimo || arredondado > maximo)
        {
            throw new ArgumentException(
                $"O valor {valor} não cabe em \"{linha.Texto}\" ({linha.Tipo}: de {minimo} a {maximo}).", nameof(valor));
        }

        return (long)arredondado;
    }
}
