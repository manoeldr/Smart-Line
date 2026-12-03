using SmartLine.Core.Enums;
using SmartLine.Core.Plc;

namespace SmartLine.Tests.Plc;

/// <summary>Tabela de PLC: uma lista só, de linhas livres (ADR 0012). Validação e o que cada linha é.</summary>
public class TabelaPlcTests
{
    private static readonly LinhaPlc Falha = new("Falha do equipamento", true, TipoDadoPlc.Bool, 10, 2, UsoPlc.ParadaInterna);
    private static readonly LinhaPlc Falta = new("Falta de produto", true, TipoDadoPlc.Bool, 11, 3, UsoPlc.ParadaExterna);
    private static readonly LinhaPlc Operando = new("Operando", true, TipoDadoPlc.Bool, 11, 7, UsoPlc.Rodando);
    private static readonly LinhaPlc Producao = new("Total de paletes", true, TipoDadoPlc.UDInt, 52, null, UsoPlc.Producao);
    private static readonly LinhaPlc Agua = new("Consumo de água", false, TipoDadoPlc.Real, 60, null, UsoPlc.SoMostrar);
    private static readonly LinhaPlc Soda = new("Soda", false, TipoDadoPlc.Real, 64, null, UsoPlc.SoMostrar);
    private static readonly LinhaPlc Energia = new("Energia", true, TipoDadoPlc.Real, 68, null, UsoPlc.SoMostrar);

    private static TabelaPlc Tabela(params LinhaPlc[] linhas) => new("Teste", 15000, linhas);

    private static string Erro(params LinhaPlc[] linhas) =>
        Assert.Throws<ArgumentException>(() => Tabela(linhas)).Message;

    // ---------------------------------------------------------------
    // Tabela padrão
    // ---------------------------------------------------------------

    [Fact]
    public void TabelaPadrao_EValida_ETemOsEnderecosDaPaletizadora()
    {
        var tabela = TabelaPlcPadrao.SanmartinWeihenstephan();

        Assert.Equal(15000, tabela.NumeroDb);
        Assert.Equal(18, tabela.Linhas.Count);
        // Os 14 estados do bloco: o mesmo UDInt no byte 8, cada um com o seu valor.
        var estados = tabela.Linhas.Where(l => l.Valor is not null).ToList();
        Assert.Equal(14, estados.Count);
        Assert.All(estados, l => Assert.Equal((TipoDadoPlc.UDInt, "8.0"), (l.Tipo, l.Endereco)));
        Assert.Equal(14, estados.Select(l => l.Valor).Distinct().Count());
        Assert.Equal(52, tabela.Linha(UsoPlc.Producao)!.Byte);
        Assert.Equal(28, tabela.Linha(UsoPlc.CodigoFalha)!.Byte);
        Assert.Equal(TipoDadoPlc.Real, tabela.Linha(UsoPlc.VelocidadeAtual)!.Tipo);
        Assert.Equal(20, tabela.Linha(UsoPlc.VelocidadeNominal)!.Byte);
        Assert.False(tabela.Le(UsoPlc.Refugo));
        Assert.Equal(56, tabela.BytesNecessarios);
        Assert.All(tabela.Linhas, l => Assert.True(l.Obrigatorio));
    }

    [Fact]
    public void TabelaPadrao_DeixaParadaPreparadaEOciosaParaOUsuarioDefinir()
    {
        var semUso = TabelaPlcPadrao.SanmartinWeihenstephan().LinhasSemUso;

        Assert.Equal(new[] { "Parada", "Preparada", "Ociosa" }, semUso.Select(l => l.Texto));
    }

    [Theory]
    [InlineData("Operando", 128, UsoPlc.Rodando)]
    [InlineData("Partindo", 2, UsoPlc.Rodando)]
    [InlineData("Parando", 256, UsoPlc.Rodando)]
    [InlineData("Falta de produto", 8, UsoPlc.ParadaExterna)]
    [InlineData("Acúmulo na saída", 16, UsoPlc.ParadaExterna)]
    [InlineData("Falta na linha ramificada", 32, UsoPlc.ParadaExterna)]
    [InlineData("Acúmulo na linha ramificada", 64, UsoPlc.ParadaExterna)]
    [InlineData("Falha externa", 2048, UsoPlc.ParadaExterna)]
    [InlineData("Falha do equipamento", 1024, UsoPlc.ParadaInterna)]
    [InlineData("Emergência", 4096, UsoPlc.ParadaInterna)]
    [InlineData("Abortando", 512, UsoPlc.ParadaInterna)]
    [InlineData("Parada", 1, null)]
    [InlineData("Preparada", 4, null)]
    [InlineData("Ociosa", 32768, null)]
    public void TabelaPadrao_TemCadaEstadoComOValorDaFcEOUso(string texto, long valor, UsoPlc? uso)
    {
        var linha = TabelaPlcPadrao.SanmartinWeihenstephan().Linhas.Single(l => l.Texto == texto);

        Assert.Equal(valor, linha.Valor);
        Assert.Equal(uso, linha.Uso);
    }

    // ---------------------------------------------------------------
    // Sinal ligado
    // ---------------------------------------------------------------

    [Fact]
    public void SinalBool_LigaComOBitEm1()
    {
        Assert.True(Operando.Ligado(1));
        Assert.False(Operando.Ligado(0));
    }

    [Fact]
    public void SinalLidoDeNumero_LigaQuandoODadoEIgualAoValor()
    {
        var operando = new LinhaPlc("Operando", true, TipoDadoPlc.UDInt, 8, null, UsoPlc.Rodando, 128);

        Assert.True(operando.Ligado(128));
        Assert.False(operando.Ligado(8));
        Assert.False(operando.Ligado(0));
        Assert.False(operando.Ligado(129));
    }

    // ---------------------------------------------------------------
    // Linha
    // ---------------------------------------------------------------

    [Theory]
    [InlineData(TipoDadoPlc.Bool, 1)]
    [InlineData(TipoDadoPlc.Int, 2)]
    [InlineData(TipoDadoPlc.Word, 2)]
    [InlineData(TipoDadoPlc.DInt, 4)]
    [InlineData(TipoDadoPlc.UDInt, 4)]
    [InlineData(TipoDadoPlc.Real, 4)]
    public void Linha_TamanhoDeCadaTipo(TipoDadoPlc tipo, int bytes)
    {
        Assert.Equal(bytes, new LinhaPlc("x", true, tipo, 0).Tamanho);
    }

    [Fact]
    public void Linha_EnderecoComoSeEscreveNaTela()
    {
        Assert.Equal("11.7", Operando.Endereco);
        Assert.Equal("52.0", Producao.Endereco);
    }

    [Theory]
    [InlineData(UsoPlc.ParadaInterna, TipoParada.Interna)]
    [InlineData(UsoPlc.ParadaExterna, TipoParada.Externa)]
    [InlineData(UsoPlc.ParadaProgramada, TipoParada.Planejada)]
    public void Linha_DeParada_TemOTipoDeParadaDoOee(UsoPlc uso, TipoParada tipo)
    {
        var linha = Falha with { Uso = uso };

        Assert.True(linha.EhSituacao);
        Assert.Equal(tipo, linha.TipoParada);
    }

    [Fact]
    public void Linha_QueNaoEParada_NaoTemTipoDeParada()
    {
        Assert.True(Operando.EhSituacao);
        Assert.Null(Operando.TipoParada);
        Assert.False(Producao.EhSituacao);
        Assert.Null(Producao.TipoParada);
        Assert.False((Falha with { Uso = null }).EhSituacao);
    }

    /// <summary>
    /// "Obrigatório" desmarcado só deixa de fora o campo extra. O que entra no cálculo é sempre
    /// coletado, marcado ou não.
    /// </summary>
    [Fact]
    public void Linha_SoOCampoExtraNaoObrigatorioEOpcional()
    {
        Assert.True(Agua.Opcional);
        Assert.False(Energia.Opcional);                             // extra, mas obrigatório
        Assert.False((Producao with { Obrigatorio = false }).Opcional);
        Assert.False((Operando with { Obrigatorio = false }).Opcional);
        Assert.False((Falha with { Obrigatorio = false, Uso = null }).Opcional);
    }

    // ---------------------------------------------------------------
    // Validação
    // ---------------------------------------------------------------

    [Fact]
    public void TabelaValida_GuardaAsLinhasNaOrdemInformada()
    {
        var tabela = Tabela(Falha, Falta, Operando, Producao, Agua);

        Assert.Equal("Teste", tabela.Nome);
        Assert.Equal(new[] { Falha, Falta, Operando, Producao, Agua }, tabela.Linhas);
        Assert.Empty(tabela.LinhasSemUso);
        Assert.Equal(64, tabela.BytesNecessarios);
    }

    [Fact]
    public void NomeETexto_SaoAparados()
    {
        var tabela = new TabelaPlc("  Enchedora  ", 10, [Operando with { Texto = "  Operando  " }]);

        Assert.Equal("Enchedora", tabela.Nome);
        Assert.Equal("Operando", tabela.Linhas[0].Texto);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void SemNome_ERecusada(string nome)
    {
        Assert.Throws<ArgumentException>(() => new TabelaPlc(nome, 15000, [Operando]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void DbMenorQue1_ERecusado(int db)
    {
        var erro = Assert.Throws<ArgumentException>(() => new TabelaPlc("Teste", db, [Operando]));

        Assert.Contains("DB", erro.Message);
    }

    [Fact]
    public void SemLinhas_ERecusada()
    {
        Assert.Contains("pelo menos uma linha", Erro());
    }

    [Fact]
    public void SemNenhumaLinhaRodando_ERecusada()
    {
        Assert.Contains("Rodando", Erro(Falha, Falta, Producao));
    }

    [Fact]
    public void LinhaSemTexto_ERecusada()
    {
        Assert.Contains("sem texto", Erro(Operando, Falha with { Texto = "  " }));
    }

    [Fact]
    public void TextoComMaisDe28Caracteres_ERecusado()
    {
        Assert.Contains("28", Erro(Operando, Falha with { Texto = new string('x', 29) }));
        _ = Tabela(Operando, Falha with { Texto = new string('x', 28) });
    }

    [Fact]
    public void TextoRepetido_ERecusado_SemDiferenciarMaiusculas()
    {
        Assert.Contains("mais de uma linha", Erro(Operando, Falta, Falha with { Texto = "FALTA DE PRODUTO" }));
    }

    [Fact]
    public void EnderecoNegativo_ERecusado()
    {
        Assert.Contains("negativo", Erro(Operando, Producao with { Byte = -1 }));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(-1)]
    [InlineData(8)]
    public void Bool_PrecisaDeBitDe0A7(int? bit)
    {
        Assert.Contains("Bool", Erro(Operando with { Bit = bit }));
    }

    [Fact]
    public void QuemNaoEBool_NaoTemBit()
    {
        Assert.Contains("sem bit", Erro(Operando, Producao with { Bit = 0 }));
    }

    [Theory]
    [InlineData(UsoPlc.Rodando)]
    [InlineData(UsoPlc.ParadaInterna)]
    [InlineData(UsoPlc.ParadaExterna)]
    [InlineData(UsoPlc.ParadaProgramada)]
    public void SinalDeSituacaoLidoDeNumero_PrecisaDoValor(UsoPlc uso)
    {
        Assert.Contains("informe o valor", Erro(Operando, new LinhaPlc("Estado", true, TipoDadoPlc.UDInt, 8, null, uso)));
        _ = Tabela(Operando, new LinhaPlc("Estado", true, TipoDadoPlc.UDInt, 8, null, uso, 3));
    }

    [Fact]
    public void SinalDeSituacao_NaoPodeSerReal()
    {
        Assert.Contains("Real", Erro(Operando, new LinhaPlc("Estado", true, TipoDadoPlc.Real, 8, null, UsoPlc.ParadaInterna, 3)));
    }

    /// <summary>O valor é só do sinal de situação lido de um número.</summary>
    [Fact]
    public void Valor_EmLinhaQueNaoUsa_ERecusado()
    {
        Assert.Contains("não usa valor", Erro(Operando with { Valor = 1 }));                   // Bool
        Assert.Contains("não usa valor", Erro(Operando, Producao with { Valor = 1 }));         // contador
        Assert.Contains("não usa valor", Erro(Operando, Energia with { Valor = 1 }));          // campo extra
    }

    /// <summary>Linha ainda sem "usar como" pode guardar o valor: o usuário escolhe o uso depois.</summary>
    [Fact]
    public void Valor_EmLinhaAindaSemUso_EAceito()
    {
        var tabela = Tabela(Operando, new LinhaPlc("Ociosa", true, TipoDadoPlc.UDInt, 8, null, null, 32768));

        Assert.Equal(32768, tabela.Linhas[1].Valor);
    }

    [Fact]
    public void DoisSinaisNoMesmoEnderecoComOMesmoValor_SaoRecusados()
    {
        var a = new LinhaPlc("Falha A", true, TipoDadoPlc.UDInt, 8, null, UsoPlc.ParadaInterna, 3);
        var b = new LinhaPlc("Falha B", true, TipoDadoPlc.UDInt, 8, null, UsoPlc.ParadaExterna, 3);

        Assert.Contains("mesmo sinal", Erro(Operando, a, b));
        Assert.Contains("mesmo sinal", Erro(Operando, Falha, Falha with { Texto = "Outra falha" }));
        _ = Tabela(Operando, a, b with { Valor = 4 });
    }

    [Theory]
    [InlineData(UsoPlc.Producao, TipoDadoPlc.Real)]
    [InlineData(UsoPlc.Refugo, TipoDadoPlc.Real)]
    public void Contador_PrecisaSerInteiro(UsoPlc uso, TipoDadoPlc tipo)
    {
        Assert.Contains("inteiro", Erro(Operando, new LinhaPlc("Contador", true, tipo, 52, null, uso)));
    }

    [Fact]
    public void Contador_NaoPodeSerBool()
    {
        Assert.Contains("inteiro", Erro(Operando, new LinhaPlc("Contador", true, TipoDadoPlc.Bool, 52, 0, UsoPlc.Producao)));
    }

    [Fact]
    public void Velocidade_NaoPodeSerBool_ECodigoDeFalhaNaoPodeSerReal()
    {
        Assert.Contains("velocidade", Erro(Operando, new LinhaPlc("Vel", true, TipoDadoPlc.Bool, 12, 0, UsoPlc.VelocidadeAtual)));
        Assert.Contains("código de falha", Erro(Operando, new LinhaPlc("Cod", true, TipoDadoPlc.Real, 28, null, UsoPlc.CodigoFalha)));
    }

    [Theory]
    [InlineData(UsoPlc.Producao, TipoDadoPlc.UDInt)]
    [InlineData(UsoPlc.Refugo, TipoDadoPlc.UDInt)]
    [InlineData(UsoPlc.VelocidadeAtual, TipoDadoPlc.Real)]
    [InlineData(UsoPlc.VelocidadeNominal, TipoDadoPlc.Real)]
    [InlineData(UsoPlc.CodigoFalha, TipoDadoPlc.UDInt)]
    public void UsoQueSoPodeAparecerUmaVez_NaoRepete(UsoPlc uso, TipoDadoPlc tipo)
    {
        var erro = Erro(
            Operando,
            new LinhaPlc("Primeira", true, tipo, 52, null, uso),
            new LinhaPlc("Segunda", true, tipo, 56, null, uso));

        Assert.Contains("Primeira", erro);
        Assert.Contains("Segunda", erro);
    }

    /// <summary>Situação e campos extras podem ter quantas linhas o usuário quiser.</summary>
    [Fact]
    public void SinaisECamposExtras_PodemRepetirOUso()
    {
        // Inclusive misturando sinal Bool com sinal lido de um número.
        var parando = new LinhaPlc("Parando", true, TipoDadoPlc.Int, 30, null, UsoPlc.Rodando, 2);
        var tabela = Tabela(Falha, Falha with { Texto = "Emergência", Bit = 4 }, Operando, Operando with { Texto = "Partindo", Bit = 1 }, parando, Agua, Soda, Energia);

        Assert.Equal(8, tabela.Linhas.Count);
    }

    /// <summary>Linha sem "usar como" pode ser guardada (o usuário termina depois); só não inicia medição.</summary>
    [Fact]
    public void LinhaSemUso_PodeSerGuardada_EApareceEmLinhasSemUso()
    {
        var tabela = Tabela(Operando, Falha with { Uso = null }, new LinhaPlc("A definir", true, TipoDadoPlc.Real, 80));

        Assert.Equal(new[] { "Falha do equipamento", "A definir" }, tabela.LinhasSemUso.Select(l => l.Texto));
    }

    // ---------------------------------------------------------------
    // Para a medição
    // ---------------------------------------------------------------

    [Fact]
    public void ParaMedicao_SemEscolherNada_TiraSoOsCamposOpcionais()
    {
        var medicao = Tabela(Falha, Operando, Producao, Agua, Soda, Energia).ParaMedicao(null);

        Assert.Equal(new[] { Falha, Operando, Producao, Energia }, medicao.Linhas);
        Assert.Equal(15000, medicao.NumeroDb);
    }

    [Fact]
    public void ParaMedicao_LevaOsOpcionaisEscolhidos_NaOrdemDaTabela_SemDiferenciarMaiusculas()
    {
        var medicao = Tabela(Falha, Operando, Agua, Soda).ParaMedicao(["soda", " CONSUMO DE ÁGUA "]);

        Assert.Equal(new[] { Falha, Operando, Agua, Soda }, medicao.Linhas);
    }

    [Theory]
    [InlineData("CO2")]            // não existe
    [InlineData("Energia")]        // extra, mas obrigatório: não é de escolher
    [InlineData("Operando")]       // não é campo extra
    public void ParaMedicao_EscolhaQueNaoECampoOpcional_ERecusada(string texto)
    {
        var tabela = Tabela(Falha, Operando, Agua, Energia);

        var erro = Assert.Throws<ArgumentException>(() => tabela.ParaMedicao([texto]));

        Assert.Contains(texto, erro.Message);
    }
}
