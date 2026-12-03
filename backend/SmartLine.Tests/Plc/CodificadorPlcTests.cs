using SmartLine.Core.Plc;

namespace SmartLine.Tests.Plc;

/// <summary>O que o <see cref="CodificadorPlc"/> escreve, o <see cref="DecodificadorPlc"/> lê de volta igual.</summary>
public class CodificadorPlcTests
{
    private static readonly DateTime Agora = new(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);

    private static LinhaPlc Linha(TipoDadoPlc tipo, int @byte, int? bit = null) =>
        new("Dado", true, tipo, @byte, bit, UsoPlc.SoMostrar);

    /// <summary>Escreve e lê de volta pela tabela (com um sinal de rodando no byte 0, que toda tabela precisa).</summary>
    private static double IdaEVolta(LinhaPlc linha, double valor, byte[]? bloco = null)
    {
        bloco ??= new byte[16];
        CodificadorPlc.Escrever(bloco, 0, linha, valor);
        var tabela = new TabelaPlc("Teste", 1, [new LinhaPlc("Rodando", true, TipoDadoPlc.Bool, 0, 0, UsoPlc.Rodando), linha]);
        return DecodificadorPlc.Decodificar(tabela, bloco, 0, Agora).Valores[1];
    }

    [Theory]
    [InlineData(TipoDadoPlc.Int, -32768d)]
    [InlineData(TipoDadoPlc.Int, 32767d)]
    [InlineData(TipoDadoPlc.Word, 65535d)]
    [InlineData(TipoDadoPlc.DInt, -2147483648d)]
    [InlineData(TipoDadoPlc.UDInt, 4294967295d)]
    [InlineData(TipoDadoPlc.UDInt, 16777217d)]
    [InlineData(TipoDadoPlc.Real, 12.25d)]
    [InlineData(TipoDadoPlc.Real, -0.5d)]
    public void CadaTipo_VaiEVoltaIgual(TipoDadoPlc tipo, double valor)
    {
        Assert.Equal(valor, IdaEVolta(Linha(tipo, 4), valor));
    }

    [Fact]
    public void UDInt_EEscritoEmBigEndian()
    {
        var bloco = new byte[8];

        CodificadorPlc.Escrever(bloco, 0, Linha(TipoDadoPlc.UDInt, 4), 1);

        Assert.Equal(new byte[] { 0, 0, 0, 1 }, bloco[4..8]);
    }

    [Fact]
    public void Bool_MudaSoOBitDaLinha()
    {
        var bloco = new byte[16];
        bloco[4] = 0b1000_0001;

        CodificadorPlc.Escrever(bloco, 0, Linha(TipoDadoPlc.Bool, 4, 3), 1);
        Assert.Equal(0b1000_1001, bloco[4]);

        CodificadorPlc.Escrever(bloco, 0, Linha(TipoDadoPlc.Bool, 4, 0), 0);
        Assert.Equal(0b1000_1000, bloco[4]);
    }

    [Fact]
    public void Inteiro_EArredondado()
    {
        Assert.Equal(13, IdaEVolta(Linha(TipoDadoPlc.Int, 4), 12.6));
    }

    [Theory]
    [InlineData(TipoDadoPlc.Int, 32768d)]
    [InlineData(TipoDadoPlc.Word, -1d)]
    [InlineData(TipoDadoPlc.UDInt, -1d)]
    [InlineData(TipoDadoPlc.UDInt, 4294967296d)]
    [InlineData(TipoDadoPlc.DInt, double.NaN)]
    public void ValorQueNaoCabeNoTipo_ERecusado(TipoDadoPlc tipo, double valor)
    {
        Assert.Throws<ArgumentException>(() => CodificadorPlc.Escrever(new byte[16], 0, Linha(tipo, 4), valor));
    }

    [Fact]
    public void BlocoQueNaoAlcancaALinha_ERecusado()
    {
        Assert.Throws<ArgumentException>(() => CodificadorPlc.Escrever(new byte[6], 0, Linha(TipoDadoPlc.UDInt, 4), 1));
        Assert.Throws<ArgumentException>(() => CodificadorPlc.Escrever(new byte[16], 8, Linha(TipoDadoPlc.UDInt, 4), 1));
    }

    [Fact]
    public void BlocoQueComecaNoMeioDoDb_UsaOByteInicial()
    {
        var bloco = new byte[8]; // bytes 40 a 47 do DB

        CodificadorPlc.Escrever(bloco, 40, Linha(TipoDadoPlc.Word, 44), 258);

        Assert.Equal(new byte[] { 1, 2 }, bloco[4..6]);
    }
}
