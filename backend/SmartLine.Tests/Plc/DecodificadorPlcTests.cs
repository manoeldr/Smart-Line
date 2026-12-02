using System.Buffers.Binary;
using SmartLine.Core.Plc;

namespace SmartLine.Tests.Plc;

/// <summary>
/// Bytes do DB viram os dados da tabela de PLC. Tudo com blocos montados à mão: é o que dá
/// para provar sem PLC; a conversa S7 de verdade é validada na bancada.
/// </summary>
public class DecodificadorPlcTests
{
    private static readonly DateTime Agora = new(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
    private static readonly StatusPlc[] UmStatus = [new StatusPlc(1, "Rodando", ContaComoPlc.Rodando)];

    private static TabelaPlc Tabela(params PontoPlc[] pontos) =>
        new("Teste", LeituraStatusPlc.PorValor, pontos, UmStatus);

    private static void UDInt(byte[] bloco, int posicao, uint valor) =>
        BinaryPrimitives.WriteUInt32BigEndian(bloco.AsSpan(posicao, 4), valor);

    private static void Real(byte[] bloco, int posicao, float valor) =>
        BinaryPrimitives.WriteSingleBigEndian(bloco.AsSpan(posicao, 4), valor);

    // ---------------------------------------------------------------
    // Tabela padrão (paletizadora)
    // ---------------------------------------------------------------

    [Fact]
    public void TabelaPadrao_LeOTrechoDoByte8Ao56()
    {
        Assert.Equal((8, 48), DecodificadorPlc.Faixa(TabelaPlcPadrao.SanmartinWeihenstephan()));
    }

    [Fact]
    public void TabelaPadrao_DecodificaCadaDadoDoEnderecoCerto()
    {
        var tabela = TabelaPlcPadrao.SanmartinWeihenstephan();
        var db = new byte[88]; // o DB inteiro da paletizadora
        UDInt(db, 8, 128);     // status: Operando
        Real(db, 12, 18.5f);   // velocidade atual
        Real(db, 20, 20f);     // velocidade nominal
        UDInt(db, 28, 4201);   // código de falha
        UDInt(db, 52, 123456); // contador de paletes

        var (inicio, tamanho) = DecodificadorPlc.Faixa(tabela);
        var amostra = DecodificadorPlc.Decodificar(tabela, db.AsSpan(inicio, tamanho), inicio, Agora);

        Assert.Equal(Agora, amostra.TimestampUtc);
        Assert.Equal(128, amostra.Status);
        Assert.Equal(123456, amostra.ContadorProducao);
        Assert.Equal(4201, amostra.CodigoFalha);
        Assert.Equal(18.5, amostra.VelocidadeAtual);
        Assert.Equal(20, amostra.VelocidadeNominal);
        Assert.Null(amostra.ContadorRefugo); // a tabela padrão não lê refugo
    }

    // ---------------------------------------------------------------
    // Tipos
    // ---------------------------------------------------------------

    /// <summary>
    /// 00 00 00 01 em big-endian vale 1. Lido ao contrário seria 16.777.216, sem erro nenhum:
    /// este é o teste que impede o número absurdo de chegar ao OEE.
    /// </summary>
    [Fact]
    public void UDInt_ELidoEmBigEndian()
    {
        var amostra = DecodificadorPlc.Decodificar(
            Tabela(new PontoPlc(DadoPlc.Status, TipoDadoPlc.UDInt, 0)), [0x00, 0x00, 0x00, 0x01], 0, Agora);

        Assert.Equal(1, amostra.Status);
    }

    [Fact]
    public void UDInt_NoTopoDaFaixa_NaoViraNegativo()
    {
        var amostra = DecodificadorPlc.Decodificar(
            Tabela(new PontoPlc(DadoPlc.Status, TipoDadoPlc.UDInt, 0)), [0xFF, 0xFF, 0xFF, 0xFF], 0, Agora);

        Assert.Equal(4_294_967_295, amostra.Status);
    }

    [Fact]
    public void DInt_TemSinal()
    {
        var amostra = DecodificadorPlc.Decodificar(
            Tabela(new PontoPlc(DadoPlc.Status, TipoDadoPlc.DInt, 0)), [0xFF, 0xFF, 0xFF, 0xFE], 0, Agora);

        Assert.Equal(-2, amostra.Status);
    }

    [Fact]
    public void IntEWord_OcupamDoisBytes_ComESemSinal()
    {
        byte[] bloco = [0xFF, 0xFE, 0xFF, 0xFE];
        var tabela = Tabela(
            new PontoPlc(DadoPlc.Status, TipoDadoPlc.Int, 0),
            new PontoPlc(DadoPlc.ContadorProducao, TipoDadoPlc.Word, 2));

        var amostra = DecodificadorPlc.Decodificar(tabela, bloco, 0, Agora);

        Assert.Equal(-2, amostra.Status);
        Assert.Equal(65534, amostra.ContadorProducao);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 1)]
    [InlineData(1, 0)]
    [InlineData(7, 0)]
    public void Bool_LeOBitDoByte(int bit, long esperado)
    {
        // 0000 0101: bits 0 e 2 ligados
        var amostra = DecodificadorPlc.Decodificar(
            Tabela(new PontoPlc(DadoPlc.Status, TipoDadoPlc.Bool, 0, bit)), [0b0000_0101], 0, Agora);

        Assert.Equal(esperado, amostra.Status);
    }

    /// <summary>1,0 em IEEE-754 big-endian é 3F 80 00 00.</summary>
    [Fact]
    public void Real_ELidoEmBigEndian()
    {
        byte[] bloco = [0x01, 0x00, 0x3F, 0x80, 0x00, 0x00];
        var tabela = Tabela(
            new PontoPlc(DadoPlc.Status, TipoDadoPlc.Int, 0),
            new PontoPlc(DadoPlc.VelocidadeAtual, TipoDadoPlc.Real, 2));

        Assert.Equal(1.0, DecodificadorPlc.Decodificar(tabela, bloco, 0, Agora).VelocidadeAtual);
    }

    [Fact]
    public void Velocidade_TambemPodeSerInteira()
    {
        byte[] bloco = [0x00, 0x01, 0x02, 0x58]; // status 1, velocidade 600
        var tabela = Tabela(
            new PontoPlc(DadoPlc.Status, TipoDadoPlc.Int, 0),
            new PontoPlc(DadoPlc.VelocidadeNominal, TipoDadoPlc.Int, 2));

        Assert.Equal(600, DecodificadorPlc.Decodificar(tabela, bloco, 0, Agora).VelocidadeNominal);
    }

    // ---------------------------------------------------------------
    // Trecho lido
    // ---------------------------------------------------------------

    [Fact]
    public void Faixa_VaiDoMenorEnderecoAoFimDoDadoMaisDistante()
    {
        var tabela = Tabela(
            new PontoPlc(DadoPlc.ContadorProducao, TipoDadoPlc.UDInt, 100),
            new PontoPlc(DadoPlc.Status, TipoDadoPlc.Int, 40));

        Assert.Equal((40, 64), DecodificadorPlc.Faixa(tabela)); // do byte 40 ao 104
    }

    [Fact]
    public void BlocoMenorQueONecessario_Rejeita_DizendoQualDadoFicouDeFora()
    {
        var tabela = Tabela(
            new PontoPlc(DadoPlc.Status, TipoDadoPlc.Int, 0),
            new PontoPlc(DadoPlc.ContadorProducao, TipoDadoPlc.UDInt, 2));

        var erro = Assert.Throws<ArgumentException>(() => DecodificadorPlc.Decodificar(tabela, new byte[5], 0, Agora));

        Assert.Contains("ContadorProducao", erro.Message);
    }

    [Fact]
    public void BlocoQueComecaDepoisDoDado_Rejeita()
    {
        var tabela = Tabela(new PontoPlc(DadoPlc.Status, TipoDadoPlc.Int, 0));

        Assert.Throws<ArgumentException>(() => DecodificadorPlc.Decodificar(tabela, new byte[8], 4, Agora));
    }

    [Fact]
    public void InstanteForaDeUtc_Rejeita()
    {
        var tabela = Tabela(new PontoPlc(DadoPlc.Status, TipoDadoPlc.Int, 0));
        var local = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Local);

        Assert.Throws<ArgumentException>(() => DecodificadorPlc.Decodificar(tabela, new byte[2], 0, local));
    }
}
