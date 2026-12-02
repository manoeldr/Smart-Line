using SmartLine.Core.Enums;
using SmartLine.Core.Plc;

namespace SmartLine.Tests.Plc;

/// <summary>Tabela de PLC: validação do cadastro e classificação do status (ADR 0012).</summary>
public class TabelaPlcTests
{
    private static readonly PontoPlc Status = new(DadoPlc.Status, TipoDadoPlc.UDInt, 8);
    private static readonly StatusPlc Operando = new(128, "Operando", ContaComoPlc.Rodando);
    private static readonly StatusPlc Falta = new(8, "Falta de produto", ContaComoPlc.ParadaExterna);
    private static readonly StatusPlc Falha = new(1024, "Falha do equipamento", ContaComoPlc.ParadaInterna);

    private static TabelaPlc Tabela(
        LeituraStatusPlc leitura = LeituraStatusPlc.PorBit,
        IEnumerable<PontoPlc>? pontos = null,
        IEnumerable<StatusPlc>? status = null) =>
        new("Teste", leitura, pontos ?? [Status], status ?? [Falha, Falta, Operando]);

    // ---------------------------------------------------------------
    // Tabela padrão
    // ---------------------------------------------------------------

    [Fact]
    public void TabelaPadrao_EValida_ETemOsEnderecosDaPaletizadora()
    {
        var tabela = TabelaPlcPadrao.SanmartinWeihenstephan();

        Assert.Equal(LeituraStatusPlc.PorBit, tabela.LeituraStatus);
        Assert.Equal(8, tabela.Ponto(DadoPlc.Status)!.Byte);
        Assert.Equal(52, tabela.Ponto(DadoPlc.ContadorProducao)!.Byte);
        Assert.Equal(28, tabela.Ponto(DadoPlc.CodigoFalha)!.Byte);
        Assert.Equal(TipoDadoPlc.Real, tabela.Ponto(DadoPlc.VelocidadeAtual)!.Tipo);
        Assert.False(tabela.Le(DadoPlc.ContadorRefugo));
        Assert.Equal(14, tabela.Status.Count);
        Assert.Equal(56, tabela.BytesNecessarios);
    }

    [Fact]
    public void TabelaPadrao_DeixaParadaPreparadaEOciosaParaOUsuarioDefinir()
    {
        var semClassificacao = TabelaPlcPadrao.SanmartinWeihenstephan().StatusSemClassificacao;

        Assert.Equal(new[] { "Parada", "Preparada", "Ociosa" }, semClassificacao.Select(s => s.Texto));
    }

    [Theory]
    [InlineData(128, "Operando", ContaComoPlc.Rodando)]
    [InlineData(2, "Partindo", ContaComoPlc.Rodando)]
    [InlineData(256, "Parando", ContaComoPlc.Rodando)]
    [InlineData(8, "Falta de produto", ContaComoPlc.ParadaExterna)]
    [InlineData(16, "Acúmulo na saída", ContaComoPlc.ParadaExterna)]
    [InlineData(2048, "Falha externa", ContaComoPlc.ParadaExterna)]
    [InlineData(1024, "Falha do equipamento", ContaComoPlc.ParadaInterna)]
    [InlineData(4096, "Emergência", ContaComoPlc.ParadaInterna)]
    [InlineData(512, "Abortando", ContaComoPlc.ParadaInterna)]
    public void TabelaPadrao_ClassificaCadaEstadoDoPlc(long valor, string texto, ContaComoPlc contaComo)
    {
        var status = ClassificadorStatusPlc.Classificar(TabelaPlcPadrao.SanmartinWeihenstephan(), valor);

        Assert.NotNull(status);
        Assert.Equal(texto, status.Texto);
        Assert.Equal(contaComo, status.ContaComo);
    }

    // ---------------------------------------------------------------
    // Classificação
    // ---------------------------------------------------------------

    [Fact]
    public void PorBit_ComDoisBitsLigados_ValeAPrimeiraLinhaDaTabela()
    {
        // Falha (1024) vem antes de Operando (128) na tabela: a falha decide.
        var status = ClassificadorStatusPlc.Classificar(Tabela(), 1024 + 128);

        Assert.Equal("Falha do equipamento", status!.Texto);
    }

    [Theory]
    [InlineData(0)]      // PLC recém-ligado: nenhuma condição ativa
    [InlineData(8192)]   // bit que a tabela não conhece
    public void PorBit_ValorForaDaTabela_DevolveNulo(long valor)
    {
        Assert.Null(ClassificadorStatusPlc.Classificar(Tabela(), valor));
    }

    [Fact]
    public void PorValor_ComparaPorIgualdade_ENaoPorBit()
    {
        var tabela = Tabela(LeituraStatusPlc.PorValor, status:
        [
            new StatusPlc(1, "Rodando", ContaComoPlc.Rodando),
            new StatusPlc(2, "Parada", ContaComoPlc.ParadaInterna),
            new StatusPlc(3, "Sem produto", ContaComoPlc.ParadaExterna)
        ]);

        // 3 tem os bits de 1 e de 2 ligados: por valor, é só o "Sem produto".
        Assert.Equal("Sem produto", ClassificadorStatusPlc.Classificar(tabela, 3)!.Texto);
        Assert.Null(ClassificadorStatusPlc.Classificar(tabela, 4));
    }

    [Fact]
    public void PorValor_AceitaZeroComoStatus()
    {
        var tabela = Tabela(LeituraStatusPlc.PorValor, status:
        [
            new StatusPlc(0, "Parada", ContaComoPlc.ParadaInterna),
            new StatusPlc(1, "Rodando", ContaComoPlc.Rodando)
        ]);

        Assert.Equal("Parada", ClassificadorStatusPlc.Classificar(tabela, 0)!.Texto);
    }

    [Theory]
    [InlineData(ContaComoPlc.ParadaInterna, TipoParada.Interna)]
    [InlineData(ContaComoPlc.ParadaExterna, TipoParada.Externa)]
    [InlineData(ContaComoPlc.ParadaProgramada, TipoParada.Planejada)]
    public void Status_DeParada_TemOTipoDeParadaDoOee(ContaComoPlc contaComo, TipoParada esperado)
    {
        Assert.Equal(esperado, new StatusPlc(1, "x", contaComo).TipoParada);
    }

    [Fact]
    public void Status_RodandoOuSemClassificacao_NaoTemTipoDeParada()
    {
        Assert.Null(new StatusPlc(1, "x", ContaComoPlc.Rodando).TipoParada);
        Assert.Null(new StatusPlc(1, "x", null).TipoParada);
    }

    // ---------------------------------------------------------------
    // Validação dos dados
    // ---------------------------------------------------------------

    [Fact]
    public void SemODadoStatus_Rejeita()
    {
        var erro = Assert.Throws<ArgumentException>(() =>
            Tabela(pontos: [new PontoPlc(DadoPlc.ContadorProducao, TipoDadoPlc.UDInt, 52)]));

        Assert.Contains("Status", erro.Message);
    }

    [Fact]
    public void DadoRepetido_Rejeita()
    {
        Assert.Throws<ArgumentException>(() =>
            Tabela(pontos: [Status, new PontoPlc(DadoPlc.Status, TipoDadoPlc.UDInt, 12)]));
    }

    [Fact]
    public void EnderecoNegativo_Rejeita()
    {
        Assert.Throws<ArgumentException>(() =>
            Tabela(pontos: [new PontoPlc(DadoPlc.Status, TipoDadoPlc.UDInt, -1)]));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(-1)]
    [InlineData(8)]
    public void Bool_SemBitValido_Rejeita(int? bit)
    {
        Assert.Throws<ArgumentException>(() =>
            Tabela(pontos: [new PontoPlc(DadoPlc.Status, TipoDadoPlc.Bool, 0, bit)]));
    }

    [Fact]
    public void Bool_ComBitDeZeroASete_Aceita()
    {
        var tabela = Tabela(LeituraStatusPlc.PorValor,
            pontos: [new PontoPlc(DadoPlc.Status, TipoDadoPlc.Bool, 0, 7)],
            status: [new StatusPlc(1, "Rodando", ContaComoPlc.Rodando), new StatusPlc(0, "Parada", ContaComoPlc.ParadaInterna)]);

        Assert.Equal(7, tabela.Ponto(DadoPlc.Status)!.Bit);
    }

    [Fact]
    public void TipoQueNaoEBool_ComBit_Rejeita()
    {
        Assert.Throws<ArgumentException>(() =>
            Tabela(pontos: [new PontoPlc(DadoPlc.Status, TipoDadoPlc.UDInt, 8, 0)]));
    }

    [Theory]
    [InlineData(DadoPlc.Status)]
    [InlineData(DadoPlc.ContadorProducao)]
    [InlineData(DadoPlc.ContadorRefugo)]
    [InlineData(DadoPlc.CodigoFalha)]
    public void DadoInteiro_ComoReal_Rejeita(DadoPlc dado)
    {
        var pontos = dado == DadoPlc.Status
            ? new[] { new PontoPlc(DadoPlc.Status, TipoDadoPlc.Real, 8) }
            : new[] { Status, new PontoPlc(dado, TipoDadoPlc.Real, 52) };

        Assert.Throws<ArgumentException>(() => Tabela(pontos: pontos));
    }

    [Theory]
    [InlineData(DadoPlc.ContadorProducao)]
    [InlineData(DadoPlc.VelocidadeAtual)]
    public void ContadorOuVelocidade_ComoBool_Rejeita(DadoPlc dado)
    {
        Assert.Throws<ArgumentException>(() =>
            Tabela(pontos: [Status, new PontoPlc(dado, TipoDadoPlc.Bool, 52, 0)]));
    }

    [Theory]
    [InlineData(TipoDadoPlc.Bool, 1)]
    [InlineData(TipoDadoPlc.Int, 2)]
    [InlineData(TipoDadoPlc.Word, 2)]
    [InlineData(TipoDadoPlc.DInt, 4)]
    [InlineData(TipoDadoPlc.UDInt, 4)]
    [InlineData(TipoDadoPlc.Real, 4)]
    public void Ponto_SabeQuantosBytesOcupa(TipoDadoPlc tipo, int tamanho)
    {
        Assert.Equal(tamanho, new PontoPlc(DadoPlc.VelocidadeAtual, tipo, 0).Tamanho);
    }

    // ---------------------------------------------------------------
    // Validação dos status
    // ---------------------------------------------------------------

    [Fact]
    public void SemNome_Rejeita()
    {
        Assert.Throws<ArgumentException>(() =>
            new TabelaPlc("  ", LeituraStatusPlc.PorBit, [Status], [Operando]));
    }

    [Fact]
    public void SemNenhumStatus_Rejeita()
    {
        Assert.Throws<ArgumentException>(() => Tabela(status: []));
    }

    [Fact]
    public void SemNenhumStatusRodando_Rejeita()
    {
        var erro = Assert.Throws<ArgumentException>(() => Tabela(status: [Falha, Falta]));

        Assert.Contains("Rodando", erro.Message);
    }

    [Fact]
    public void ValorRepetido_Rejeita()
    {
        Assert.Throws<ArgumentException>(() =>
            Tabela(status: [Operando, new StatusPlc(128, "Outro", ContaComoPlc.ParadaInterna)]));
    }

    [Fact]
    public void TextoRepetido_Rejeita_SemDiferenciarMaiusculas()
    {
        Assert.Throws<ArgumentException>(() =>
            Tabela(status: [Operando, new StatusPlc(1, "OPERANDO", ContaComoPlc.ParadaInterna)]));
    }

    [Fact]
    public void TextoVazio_Rejeita()
    {
        Assert.Throws<ArgumentException>(() =>
            Tabela(status: [Operando, new StatusPlc(1, "   ", ContaComoPlc.ParadaInterna)]));
    }

    [Fact]
    public void TextoMaiorQueOMotivoDeParada_Rejeita()
    {
        var texto = new string('x', TabelaPlc.TamanhoMaximoTexto + 1);

        Assert.Throws<ArgumentException>(() =>
            Tabela(status: [Operando, new StatusPlc(1, texto, ContaComoPlc.ParadaInterna)]));
    }

    [Fact]
    public void PorBit_ComValorZero_Rejeita()
    {
        Assert.Throws<ArgumentException>(() =>
            Tabela(status: [Operando, new StatusPlc(0, "Zero", ContaComoPlc.ParadaInterna)]));
    }

    [Fact]
    public void TextoENome_SaoGuardadosSemEspacosNasPontas()
    {
        var tabela = new TabelaPlc("  Minha tabela ", LeituraStatusPlc.PorBit, [Status],
            [new StatusPlc(128, "  Operando ", ContaComoPlc.Rodando)]);

        Assert.Equal("Minha tabela", tabela.Nome);
        Assert.Equal("Operando", tabela.Status[0].Texto);
    }
}
