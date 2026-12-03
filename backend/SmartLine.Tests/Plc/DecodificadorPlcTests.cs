using System.Buffers.Binary;
using SmartLine.Core.Plc;

namespace SmartLine.Tests.Plc;

/// <summary>
/// Bytes do DB viram os dados da tabela de PLC. Tudo com blocos montados à mão: é o que dá
/// para provar sem PLC; a conversa S7 de verdade é validada na bancada.
/// </summary>
public class DecodificadorPlcTests
{
    private static readonly DateTime Agora = new(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);

    // Toda tabela precisa de um sinal de rodando; fica no byte 0, fora do caminho dos testes.
    private static readonly LinhaPlc Rodando = new("Rodando", true, TipoDadoPlc.Bool, 0, 0, UsoPlc.Rodando);

    private static TabelaPlc Tabela(params LinhaPlc[] linhas) => new("Teste", 100, [Rodando, .. linhas]);

    private static LinhaPlc Extra(TipoDadoPlc tipo, int @byte, int? bit = null) =>
        new("Extra", true, tipo, @byte, bit, UsoPlc.SoMostrar);

    /// <summary>Decodifica e devolve o valor da linha "Extra" (a segunda da tabela).</summary>
    private static double ValorExtra(TipoDadoPlc tipo, int @byte, byte[] bloco, int? bit = null) =>
        DecodificadorPlc.Decodificar(Tabela(Extra(tipo, @byte, bit)), bloco, 0, Agora).Valores[1];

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

    /// <summary>O bloco é montado como o PLC faz: o estado é um UDInt no byte 8 (128 = operando).</summary>
    [Fact]
    public void TabelaPadrao_DecodificaCadaDadoDoEnderecoCerto()
    {
        var tabela = TabelaPlcPadrao.SanmartinWeihenstephan();
        var db = new byte[88]; // o DB inteiro da paletizadora
        UDInt(db, 8, 128);     // estado: Operando
        Real(db, 12, 18.5f);   // velocidade atual
        Real(db, 20, 20f);     // velocidade de projeto
        UDInt(db, 28, 4201);   // código de falha
        UDInt(db, 52, 123456); // total de paletes

        var (inicio, tamanho) = DecodificadorPlc.Faixa(tabela);
        var amostra = DecodificadorPlc.Decodificar(tabela, db.AsSpan(inicio, tamanho), inicio, Agora);

        Assert.Equal(Agora, amostra.TimestampUtc);
        Assert.Equal("Operando", amostra.Situacao!.Texto);
        Assert.Equal(123456, amostra.ContadorProducao);
        Assert.Equal(4201, amostra.CodigoFalha);
        Assert.Equal(18.5, amostra.VelocidadeAtual);
        Assert.Equal(20, amostra.VelocidadeNominal);
        Assert.Null(amostra.ContadorRefugo); // a tabela padrão não lê refugo
        Assert.Equal(tabela.Linhas.Count, amostra.Valores.Count);
    }

    /// <summary>Cada valor que a FC do PLC move para o estado liga o sinal certo da tabela padrão, e só ele.</summary>
    [Theory]
    [InlineData(1u, "Parada")]
    [InlineData(2u, "Partindo")]
    [InlineData(4u, "Preparada")]
    [InlineData(8u, "Falta de produto")]
    [InlineData(16u, "Acúmulo na saída")]
    [InlineData(32u, "Falta na linha ramificada")]
    [InlineData(64u, "Acúmulo na linha ramificada")]
    [InlineData(128u, "Operando")]
    [InlineData(256u, "Parando")]
    [InlineData(512u, "Abortando")]
    [InlineData(1024u, "Falha do equipamento")]
    [InlineData(2048u, "Falha externa")]
    [InlineData(4096u, "Emergência")]
    [InlineData(32768u, "Ociosa")]
    public void TabelaPadrao_CadaEstadoDoBlocoAcendeOSinalCerto(uint estado, string texto)
    {
        var tabela = TabelaPlcPadrao.SanmartinWeihenstephan();
        var db = new byte[88];
        UDInt(db, 8, estado);

        var amostra = DecodificadorPlc.Decodificar(tabela, db, 0, Agora);

        // Não dá para olhar a Situacao: Parada, Preparada e Ociosa ainda não têm "usar como"
        // na tabela padrão. Olha-se linha a linha, entre as que têm valor (os estados).
        var ligados = tabela.Linhas
            .Where((l, i) => l.Valor is not null && l.Ligado(amostra.Valores[i]))
            .Select(l => l.Texto);
        Assert.Equal(new[] { texto }, ligados);
    }

    // ---------------------------------------------------------------
    // Situação
    // ---------------------------------------------------------------

    private static readonly TabelaPlc Sinais = new("Sinais", 100,
    [
        new LinhaPlc("Falha", true, TipoDadoPlc.Bool, 0, 2, UsoPlc.ParadaInterna),
        new LinhaPlc("Falta", true, TipoDadoPlc.Bool, 0, 1, UsoPlc.ParadaExterna),
        new LinhaPlc("Operando", true, TipoDadoPlc.Bool, 0, 0, UsoPlc.Rodando),
        new LinhaPlc("Porta aberta", true, TipoDadoPlc.Bool, 0, 7, UsoPlc.SoMostrar)
    ]);

    [Fact]
    public void ComMaisDeUmSinalLigado_ValeOQueEstaMaisAcimaNaTabela()
    {
        var amostra = DecodificadorPlc.Decodificar(Sinais, [0b0000_0111], 0, Agora);

        Assert.Equal("Falha", amostra.Situacao!.Texto);
    }

    [Fact]
    public void SemNenhumSinalLigado_ASituacaoVemNula()
    {
        var amostra = DecodificadorPlc.Decodificar(Sinais, [0b0000_0000], 0, Agora);

        Assert.Null(amostra.Situacao);
    }

    // Situação num número só, como no bloco Weihenstephan: liga a linha cujo valor é o que está no DB.
    private static readonly TabelaPlc PorNumero = new("Por número", 100,
    [
        new LinhaPlc("Rodando", true, TipoDadoPlc.Int, 0, null, UsoPlc.Rodando, 1),
        new LinhaPlc("Parada", true, TipoDadoPlc.Int, 0, null, UsoPlc.ParadaProgramada, 2),
        new LinhaPlc("Falha", true, TipoDadoPlc.Int, 0, null, UsoPlc.ParadaInterna, 3),
        new LinhaPlc("Porta aberta", true, TipoDadoPlc.Bool, 2, 0, UsoPlc.ParadaInterna)
    ]);

    [Theory]
    [InlineData(1, "Rodando")]
    [InlineData(2, "Parada")]
    [InlineData(3, "Falha")]
    public void SituacaoPorNumero_LigaALinhaComOValorLido(int numero, string texto)
    {
        var amostra = DecodificadorPlc.Decodificar(PorNumero, [0, (byte)numero, 0], 0, Agora);

        Assert.Equal(texto, amostra.Situacao!.Texto);
    }

    [Theory]
    [InlineData(0)]   // PLC recém-ligado
    [InlineData(9)]   // número que a tabela não tem
    public void SituacaoPorNumero_ValorQueATabelaNaoTem_VemNula(int numero)
    {
        Assert.Null(DecodificadorPlc.Decodificar(PorNumero, [0, (byte)numero, 0], 0, Agora).Situacao);
    }

    /// <summary>Sinal Bool e sinal por número convivem; ligados juntos, vale o mais acima.</summary>
    [Fact]
    public void SituacaoPorNumero_ConviveComSinalBool()
    {
        Assert.Equal("Porta aberta", DecodificadorPlc.Decodificar(PorNumero, [0, 9, 1], 0, Agora).Situacao!.Texto);
        Assert.Equal("Rodando", DecodificadorPlc.Decodificar(PorNumero, [0, 1, 1], 0, Agora).Situacao!.Texto);
    }

    /// <summary>Um Bool que é só campo extra não é situação, mesmo ligado.</summary>
    [Fact]
    public void BoolQueNaoESinalDeSituacao_NaoViraSituacao()
    {
        var amostra = DecodificadorPlc.Decodificar(Sinais, [0b1000_0000], 0, Agora);

        Assert.Null(amostra.Situacao);
        Assert.Equal(new double[] { 0, 0, 0, 1 }, amostra.Valores.ToArray());
    }

    /// <summary>Linha ainda sem "usar como" é lida (aparece no testar leitura), mas não é situação.</summary>
    [Fact]
    public void LinhaSemUso_ELida_MasNaoESituacao()
    {
        var tabela = new TabelaPlc("Teste", 100,
        [
            new LinhaPlc("Ociosa", true, TipoDadoPlc.Bool, 0, 1, null),
            new LinhaPlc("Operando", true, TipoDadoPlc.Bool, 0, 0, UsoPlc.Rodando)
        ]);

        var amostra = DecodificadorPlc.Decodificar(tabela, [0b0000_0010], 0, Agora);

        Assert.Null(amostra.Situacao);
        Assert.Equal(new double[] { 1, 0 }, amostra.Valores.ToArray());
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
        Assert.Equal(1, ValorExtra(TipoDadoPlc.UDInt, 1, [0, 0x00, 0x00, 0x00, 0x01]));
    }

    /// <summary>Acima de 2.147.483.647 um inteiro com sinal viraria negativo; e nada se perde no caminho.</summary>
    [Theory]
    [InlineData(4_000_000_000u)]
    [InlineData(16_777_217u)] // o primeiro inteiro que não cabe num float
    [InlineData(uint.MaxValue)]
    public void UDInt_Grande_ChegaExato(uint valor)
    {
        var bloco = new byte[5];
        UDInt(bloco, 1, valor);

        Assert.Equal(valor, ValorExtra(TipoDadoPlc.UDInt, 1, bloco));
    }

    [Fact]
    public void Contador_UDIntGrande_ChegaExato()
    {
        var bloco = new byte[5];
        UDInt(bloco, 1, 4_000_000_001u);
        var tabela = Tabela(new LinhaPlc("Produção", true, TipoDadoPlc.UDInt, 1, null, UsoPlc.Producao));

        Assert.Equal(4_000_000_001L, DecodificadorPlc.Decodificar(tabela, bloco, 0, Agora).ContadorProducao);
    }

    [Fact]
    public void DInt_AceitaNegativo()
    {
        Assert.Equal(-2, ValorExtra(TipoDadoPlc.DInt, 1, [0, 0xFF, 0xFF, 0xFF, 0xFE]));
    }

    [Fact]
    public void Int_TemDoisBytesComSinal()
    {
        Assert.Equal(-2, ValorExtra(TipoDadoPlc.Int, 1, [0, 0xFF, 0xFE]));
    }

    [Fact]
    public void Word_TemDoisBytesSemSinal()
    {
        Assert.Equal(65534, ValorExtra(TipoDadoPlc.Word, 1, [0, 0xFF, 0xFE]));
    }

    [Fact]
    public void Real_ELidoEmBigEndian()
    {
        var bloco = new byte[5];
        Real(bloco, 1, 12.25f);

        Assert.Equal(12.25, ValorExtra(TipoDadoPlc.Real, 1, bloco));
    }

    [Theory]
    [InlineData(0, 1.0)]
    [InlineData(1, 0.0)]
    [InlineData(3, 1.0)]
    [InlineData(7, 0.0)]
    public void Bool_LeOBitPedido(int bit, double esperado)
    {
        // 0b0000_1001: bits 0 e 3 ligados.
        Assert.Equal(esperado, ValorExtra(TipoDadoPlc.Bool, 1, [0, 0b0000_1001], bit));
    }

    // ---------------------------------------------------------------
    // Faixa e erros
    // ---------------------------------------------------------------

    [Fact]
    public void Faixa_VaiDoMenorEnderecoAoFimDoDadoMaisDistante()
    {
        var tabela = new TabelaPlc("Teste", 100,
        [
            new LinhaPlc("Operando", true, TipoDadoPlc.Bool, 40, 0, UsoPlc.Rodando),
            new LinhaPlc("Produção", true, TipoDadoPlc.UDInt, 100, null, UsoPlc.Producao),
            new LinhaPlc("Nível", true, TipoDadoPlc.Int, 20, null, UsoPlc.SoMostrar)
        ]);

        Assert.Equal((20, 84), DecodificadorPlc.Faixa(tabela));
    }

    [Fact]
    public void BlocoQueComecaNoMeioDoDb_UsaOByteInicial()
    {
        var tabela = new TabelaPlc("Teste", 100,
        [
            new LinhaPlc("Operando", true, TipoDadoPlc.Bool, 40, 0, UsoPlc.Rodando),
            new LinhaPlc("Produção", true, TipoDadoPlc.UDInt, 44, null, UsoPlc.Producao)
        ]);
        var bloco = new byte[8]; // bytes 40 a 47 do DB
        bloco[0] = 1;
        UDInt(bloco, 4, 777);

        var amostra = DecodificadorPlc.Decodificar(tabela, bloco, 40, Agora);

        Assert.Equal("Operando", amostra.Situacao!.Texto);
        Assert.Equal(777, amostra.ContadorProducao);
    }

    [Fact]
    public void BlocoCurto_DaErroDizendoQualDadoNaoAlcancou()
    {
        var tabela = Tabela(new LinhaPlc("Produção", true, TipoDadoPlc.UDInt, 52, null, UsoPlc.Producao));

        var erro = Assert.Throws<ArgumentException>(() => DecodificadorPlc.Decodificar(tabela, new byte[10], 0, Agora));

        Assert.Contains("Produção", erro.Message);
    }

    [Fact]
    public void InstanteForaDeUtc_ERecusado()
    {
        var local = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Local);

        Assert.Throws<ArgumentException>(() => DecodificadorPlc.Decodificar(Tabela(), [1], 0, local));
    }
}
