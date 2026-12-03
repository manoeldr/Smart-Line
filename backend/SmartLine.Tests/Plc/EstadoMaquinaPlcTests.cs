using SmartLine.Core.Coleta;
using SmartLine.Core.Enums;
using SmartLine.Core.Iot;
using SmartLine.Core.Plc;

namespace SmartLine.Tests.Plc;

/// <summary>
/// <see cref="EstadoMaquinaPlc"/>: leituras do PLC viram produção, paradas e comunicação.
/// Cada teste monta as leituras à mão, com o relógio em segundos a partir de um instante fixo.
/// </summary>
public class EstadoMaquinaPlcTests
{
    private const long Operando = 128;
    private const long Falta = 8;
    private const long Falha = 1024;
    private const long Programada = 1;

    private static readonly DateTime Inicio = new(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid MotivoFalta = Guid.NewGuid();
    private static readonly Guid MotivoFalha = Guid.NewGuid();

    private static DateTime T(int segundos) => Inicio.AddSeconds(segundos);

    // Um sinal (Bool) por situação. Os números acima são só o apelido de cada sinal nos testes.
    private static readonly TabelaPlc Tabela = new(
        "Teste",
        15000,
        [
            new LinhaPlc("Falha do equipamento", true, TipoDadoPlc.Bool, 10, 2, UsoPlc.ParadaInterna),
            new LinhaPlc("Falta de produto", true, TipoDadoPlc.Bool, 11, 3, UsoPlc.ParadaExterna),
            new LinhaPlc("Parada", true, TipoDadoPlc.Bool, 11, 0, UsoPlc.ParadaProgramada),
            new LinhaPlc("Operando", true, TipoDadoPlc.Bool, 11, 7, UsoPlc.Rodando),
            new LinhaPlc("Produção", true, TipoDadoPlc.UDInt, 52, null, UsoPlc.Producao),
            new LinhaPlc("Refugo", true, TipoDadoPlc.UDInt, 56, null, UsoPlc.Refugo)
        ]);

    /// <summary>O sinal de situação ligado; nulo quando o valor não é de nenhum (nenhum sinal ligado).</summary>
    private static LinhaPlc? Sinal(long status) => status switch
    {
        Falha => Tabela.Linhas[0],
        Falta => Tabela.Linhas[1],
        Programada => Tabela.Linhas[2],
        Operando => Tabela.Linhas[3],
        _ => null
    };

    private static EstadoMaquinaPlc Estado(int z = 10, int multiplicador = 1, long? contadorRestaurado = null,
        DateTime? semComunicacaoDesde = null, DateTime? inicioColeta = null) =>
        new(
            new ConfiguracaoColetaPlc(
                Tabela,
                multiplicador,
                TimeSpan.FromSeconds(z),
                TimeSpan.FromSeconds(90),
                new Dictionary<string, Guid> { ["Falta de produto"] = MotivoFalta, ["Falha do equipamento"] = MotivoFalha }),
            contadorRestaurado,
            null,
            semComunicacaoDesde,
            inicioColeta);

    private static AmostraPlc Leitura(int segundos, long status, long contador = 100, long? refugo = null) =>
        new() { TimestampUtc = T(segundos), Situacao = Sinal(status), ContadorProducao = contador, ContadorRefugo = refugo };

    // ---------------------------------------------------------------
    // Produção
    // ---------------------------------------------------------------

    [Fact]
    public void PrimeiraLeitura_SoViraReferencia()
    {
        var estado = Estado();

        var eventos = estado.Processar(Leitura(0, Operando, contador: 5000));

        Assert.Empty(eventos);
        Assert.Equal(SituacaoMaquina.Rodando, estado.Situacao);
        Assert.Equal(5000, estado.ContadorProducaoBruto);
    }

    [Fact]
    public void Producao_EADiferencaDoContador_VezesOMultiplicador()
    {
        var estado = Estado(multiplicador: 1200);
        estado.Processar(Leitura(0, Operando, contador: 100));

        var eventos = estado.Processar(Leitura(1, Operando, contador: 102));

        var producao = Assert.IsType<ProducaoApurada>(Assert.Single(eventos));
        Assert.Equal(2400, producao.Garrafas);
        Assert.Equal(0, producao.Rejeito);
        Assert.False(producao.SemComunicacao);
        Assert.Equal(T(1), producao.InstanteUtc);
    }

    [Fact]
    public void Refugo_EContadoAParte()
    {
        var estado = Estado();
        estado.Processar(Leitura(0, Operando, contador: 100, refugo: 10));

        var eventos = estado.Processar(Leitura(1, Operando, contador: 105, refugo: 12));

        var producao = Assert.IsType<ProducaoApurada>(Assert.Single(eventos));
        Assert.Equal(5, producao.Garrafas);
        Assert.Equal(2, producao.Rejeito);
    }

    /// <summary>Máquina lenta: várias leituras sem contar. Quem diz se parou é o sinal de situação.</summary>
    [Fact]
    public void ContadorParado_ComStatusOperando_NaoEParada()
    {
        var estado = Estado();
        estado.Processar(Leitura(0, Operando));

        for (var s = 1; s <= 600; s++)
            Assert.Empty(estado.Processar(Leitura(s, Operando)));

        Assert.Equal(SituacaoMaquina.Rodando, estado.Situacao);
    }

    [Fact]
    public void ContadorQueVoltou_NaoGeraProducaoNegativa_EViraNovaReferencia()
    {
        var estado = Estado();
        estado.Processar(Leitura(0, Operando, contador: 5000));

        var eventos = estado.Processar(Leitura(1, Operando, contador: 3));

        var reinicio = Assert.IsType<ContadorReiniciado>(Assert.Single(eventos));
        Assert.Equal(5000, reinicio.ValorAnterior);
        Assert.Equal(3, reinicio.ValorNovo);

        var depois = estado.Processar(Leitura(2, Operando, contador: 5));
        Assert.Equal(2, Assert.IsType<ProducaoApurada>(Assert.Single(depois)).Garrafas);
    }

    [Fact]
    public void RetomadaComContadorGuardado_APrimeiraLeituraJaGeraProducao()
    {
        var estado = Estado(contadorRestaurado: 100);

        var eventos = estado.Processar(Leitura(0, Operando, contador: 130));

        Assert.Equal(30, Assert.IsType<ProducaoApurada>(Assert.Single(eventos)).Garrafas);
    }

    // ---------------------------------------------------------------
    // Paradas
    // ---------------------------------------------------------------

    [Fact]
    public void StatusDeParada_PorMenosQueZ_NaoViraParada()
    {
        var estado = Estado(z: 10);
        estado.Processar(Leitura(0, Operando));

        Assert.Empty(estado.Processar(Leitura(1, Falta)));
        Assert.Empty(estado.Processar(Leitura(5, Falta)));
        Assert.Empty(estado.Processar(Leitura(9, Operando)));
        Assert.Empty(estado.Processar(Leitura(30, Operando)));

        Assert.Equal(SituacaoMaquina.Rodando, estado.Situacao);
    }

    [Fact]
    public void StatusDeParada_PorZ_ViraParada_ComInicioNaMudancaDoStatus()
    {
        var estado = Estado(z: 10);
        estado.Processar(Leitura(0, Operando));
        estado.Processar(Leitura(3, Falta));
        Assert.Empty(estado.Processar(Leitura(12, Falta)));

        var eventos = estado.Processar(Leitura(13, Falta));

        var parada = Assert.IsType<ParadaIniciada>(Assert.Single(eventos));
        Assert.Equal(T(3), parada.InstanteUtc);
        Assert.Equal(TipoParada.Externa, parada.Classificacao.Tipo);
        Assert.Equal(MotivoFalta, parada.Classificacao.MotivoParadaId);
        Assert.Equal(SituacaoMaquina.Parada, estado.Situacao);
        Assert.Equal(T(3), estado.InicioParadaUtc);
    }

    [Fact]
    public void ZIgualAZero_RegistraAParadaNaHora()
    {
        var estado = Estado(z: 0);
        estado.Processar(Leitura(0, Operando));

        var eventos = estado.Processar(Leitura(1, Falha));

        var parada = Assert.IsType<ParadaIniciada>(Assert.Single(eventos));
        Assert.Equal(T(1), parada.InstanteUtc);
        Assert.Equal(TipoParada.Interna, parada.Classificacao.Tipo);
        Assert.Equal(MotivoFalha, parada.Classificacao.MotivoParadaId);
    }

    [Fact]
    public void StatusProgramada_AbreParadaPlanejada_SemMotivoQuandoNaoHaCadastro()
    {
        var estado = Estado(z: 0);
        estado.Processar(Leitura(0, Operando));

        var parada = Assert.IsType<ParadaIniciada>(Assert.Single(estado.Processar(Leitura(1, Programada))));

        Assert.Equal(TipoParada.Planejada, parada.Classificacao.Tipo);
        Assert.Null(parada.Classificacao.MotivoParadaId);
    }

    [Fact]
    public void VoltouARodar_EncerraAParadaNoInstanteDaLeitura()
    {
        var estado = Estado(z: 0);
        estado.Processar(Leitura(0, Operando));
        estado.Processar(Leitura(1, Falta));

        var eventos = estado.Processar(Leitura(40, Operando));

        Assert.Equal(T(40), Assert.IsType<ParadaEncerrada>(Assert.Single(eventos)).InstanteUtc);
        Assert.Equal(SituacaoMaquina.Rodando, estado.Situacao);
        Assert.Null(estado.ClassificacaoAtual);
    }

    [Fact]
    public void StatusMudaComAMaquinaParada_ValeAPrimeiraCausa()
    {
        var estado = Estado(z: 0);
        estado.Processar(Leitura(0, Operando));
        estado.Processar(Leitura(1, Falta));

        Assert.Empty(estado.Processar(Leitura(5, Falha)));

        Assert.Equal(MotivoFalta, estado.ClassificacaoAtual!.MotivoParadaId);
        Assert.Equal("Falha do equipamento", estado.SinalAtual!.Texto);
    }

    [Fact]
    public void StatusMudaAntesDeZ_AParadaNasceComAPrimeiraCausa()
    {
        var estado = Estado(z: 10);
        estado.Processar(Leitura(0, Operando));
        estado.Processar(Leitura(2, Falta));
        estado.Processar(Leitura(6, Falha));

        var parada = Assert.IsType<ParadaIniciada>(Assert.Single(estado.Processar(Leitura(12, Falha))));

        Assert.Equal(T(2), parada.InstanteUtc);
        Assert.Equal(MotivoFalta, parada.Classificacao.MotivoParadaId);
    }

    [Fact]
    public void ProducaoComAMaquinaParada_EContada_MasNaoEncerraAParada()
    {
        var estado = Estado(z: 0);
        estado.Processar(Leitura(0, Operando, contador: 100));
        estado.Processar(Leitura(1, Falta, contador: 100));

        var eventos = estado.Processar(Leitura(2, Falta, contador: 101));

        Assert.IsType<ProducaoApurada>(Assert.Single(eventos));
        Assert.Equal(SituacaoMaquina.Parada, estado.Situacao);
    }

    [Theory]
    [InlineData(0)]      // PLC recém-ligado
    [InlineData(8192)]   // bit que a tabela não conhece
    public void NenhumSinalLigado_MantemASituacao_EAvisa(long valor)
    {
        var estado = Estado(z: 0);
        estado.Processar(Leitura(0, Operando));

        Assert.Empty(estado.Processar(Leitura(1, valor)));
        Assert.Empty(estado.Processar(Leitura(60, valor)));

        Assert.Equal(SituacaoMaquina.Rodando, estado.Situacao);
        Assert.True(estado.SemSinalDeSituacao);
        Assert.Equal("Operando", estado.SinalAtual!.Texto);

        estado.Processar(Leitura(61, Operando));
        Assert.False(estado.SemSinalDeSituacao);
    }

    [Fact]
    public void Encerrar_FechaAParadaEmCurso()
    {
        var estado = Estado(z: 0);
        estado.Processar(Leitura(0, Operando));
        estado.Processar(Leitura(1, Falta));

        var eventos = estado.Encerrar(T(50));

        Assert.Equal(T(50), Assert.IsType<ParadaEncerrada>(Assert.Single(eventos)).InstanteUtc);
        Assert.Empty(Estado().Encerrar(T(50)));
    }

    // ---------------------------------------------------------------
    // Comunicação
    // ---------------------------------------------------------------

    [Fact]
    public void SemLeituraPor90s_PerdeAComunicacao_DesdeAUltimaLeitura()
    {
        var estado = Estado();
        estado.Processar(Leitura(0, Operando));
        estado.Processar(Leitura(30, Operando));

        Assert.Empty(estado.Verificar(T(119)));
        var eventos = estado.Verificar(T(120));

        Assert.Equal(T(30), Assert.IsType<ComunicacaoPerdida>(Assert.Single(eventos)).InstanteUtc);
        Assert.Equal(SituacaoMaquina.SemComunicacao, estado.Situacao);
        Assert.Empty(estado.Verificar(T(500)));
    }

    [Fact]
    public void PerdaDeComunicacao_FechaAParadaEmCurso_NaUltimaLeitura()
    {
        var estado = Estado(z: 0);
        estado.Processar(Leitura(0, Operando));
        estado.Processar(Leitura(10, Falha));
        estado.Processar(Leitura(30, Falha));

        var eventos = estado.Verificar(T(120));

        Assert.Equal(2, eventos.Count);
        Assert.Equal(T(30), Assert.IsType<ParadaEncerrada>(eventos[0]).InstanteUtc);
        Assert.Equal(T(30), Assert.IsType<ComunicacaoPerdida>(eventos[1]).InstanteUtc);
        Assert.Null(estado.ClassificacaoAtual);
    }

    [Fact]
    public void VoltaDaComunicacao_GravaAProducaoDoPeriodoComoSemComunicacao()
    {
        var estado = Estado(multiplicador: 10);
        estado.Processar(Leitura(0, Operando, contador: 100));
        estado.Verificar(T(90));

        var eventos = estado.Processar(Leitura(300, Operando, contador: 107));

        Assert.Equal(2, eventos.Count);
        var volta = Assert.IsType<ComunicacaoRestabelecida>(eventos[0]);
        Assert.Equal(T(300), volta.InstanteUtc);
        Assert.False(volta.ProducaoNaoRecuperada);
        var producao = Assert.IsType<ProducaoApurada>(eventos[1]);
        Assert.Equal(70, producao.Garrafas);
        Assert.True(producao.SemComunicacao);
        Assert.Equal(SituacaoMaquina.Rodando, estado.Situacao);
    }

    /// <summary>Ninguém chamou Verificar no meio: a própria leitura mostra que houve um buraco.</summary>
    [Fact]
    public void LeituraDepoisDeUmBuraco_RegistraAQuedaEAVolta()
    {
        var estado = Estado();
        estado.Processar(Leitura(0, Operando));

        var eventos = estado.Processar(Leitura(200, Operando));

        Assert.Equal(2, eventos.Count);
        Assert.Equal(T(0), Assert.IsType<ComunicacaoPerdida>(eventos[0]).InstanteUtc);
        Assert.Equal(T(200), Assert.IsType<ComunicacaoRestabelecida>(eventos[1]).InstanteUtc);
    }

    [Fact]
    public void VoltaDaComunicacao_ComContadorZerado_MarcaProducaoNaoRecuperada()
    {
        var estado = Estado();
        estado.Processar(Leitura(0, Operando, contador: 5000));
        estado.Verificar(T(90));

        var eventos = estado.Processar(Leitura(300, Operando, contador: 4));

        Assert.True(Assert.IsType<ComunicacaoRestabelecida>(eventos[0]).ProducaoNaoRecuperada);
        Assert.IsType<ContadorReiniciado>(eventos[1]);
        Assert.Equal(2, eventos.Count);
    }

    [Fact]
    public void VoltaDaComunicacao_ComStatusDeParada_AbreParadaAPartirDaVolta()
    {
        var estado = Estado(z: 10);
        estado.Processar(Leitura(0, Operando));
        estado.Verificar(T(90));
        estado.Processar(Leitura(300, Falha));

        var eventos = estado.Processar(Leitura(310, Falha));

        Assert.Equal(T(300), Assert.IsType<ParadaIniciada>(Assert.Single(eventos)).InstanteUtc);
    }

    [Fact]
    public void NuncaChegouLeitura_PerdeAComunicacaoDesdeOInicioDaColeta()
    {
        var estado = Estado(inicioColeta: T(0));

        Assert.Empty(estado.Verificar(T(89)));
        var eventos = estado.Verificar(T(90));

        Assert.Equal(T(0), Assert.IsType<ComunicacaoPerdida>(Assert.Single(eventos)).InstanteUtc);
    }

    [Fact]
    public void RetomadaSemComunicacao_APrimeiraLeituraRestabelece()
    {
        var estado = Estado(contadorRestaurado: 100, semComunicacaoDesde: T(0));

        var eventos = estado.Processar(Leitura(600, Operando, contador: 150));

        Assert.IsType<ComunicacaoRestabelecida>(eventos[0]);
        var producao = Assert.IsType<ProducaoApurada>(eventos[1]);
        Assert.Equal(50, producao.Garrafas);
        Assert.True(producao.SemComunicacao);
    }

    // ---------------------------------------------------------------
    // Entrada inválida
    // ---------------------------------------------------------------

    [Fact]
    public void LeituraForaDeOrdem_EIgnorada()
    {
        var estado = Estado();
        estado.Processar(Leitura(10, Operando, contador: 100));

        Assert.Empty(estado.Processar(Leitura(5, Operando, contador: 50)));
        Assert.Equal(100, estado.ContadorProducaoBruto);
    }

    // ---------------------------------------------------------------
    // Campos extras
    // ---------------------------------------------------------------

    [Fact]
    public void CamposExtras_SaemDaUltimaLeitura_SoDasLinhasComCampoDaMaquina()
    {
        var agua = Guid.NewGuid();
        var energia = Guid.NewGuid();
        var tabela = new TabelaPlc("Teste", 15000,
        [
            new LinhaPlc("Operando", true, TipoDadoPlc.Bool, 11, 7, UsoPlc.Rodando),
            new LinhaPlc("Produção", true, TipoDadoPlc.UDInt, 52, null, UsoPlc.Producao),
            new LinhaPlc("Consumo de água", true, TipoDadoPlc.Real, 60, null, UsoPlc.SoMostrar),
            new LinhaPlc("Energia", true, TipoDadoPlc.Real, 64, null, UsoPlc.SoMostrar),
            new LinhaPlc("Sem campo", true, TipoDadoPlc.Real, 68, null, UsoPlc.SoMostrar),
            new LinhaPlc("Estragado", true, TipoDadoPlc.Real, 72, null, UsoPlc.SoMostrar)
        ]);
        var estado = new EstadoMaquinaPlc(new ConfiguracaoColetaPlc(
            tabela, 1, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90),
            camposPorLinha: new Dictionary<string, Guid> { ["consumo de água"] = agua, ["Energia"] = energia, ["Estragado"] = Guid.NewGuid() }));

        Assert.Empty(estado.CamposExtras()); // antes da primeira leitura

        estado.Processar(new AmostraPlc { TimestampUtc = T(0), Situacao = tabela.Linhas[0], ContadorProducao = 100, Valores = [1, 100, 12.5, 7, 3, double.NaN] });
        estado.Processar(new AmostraPlc { TimestampUtc = T(1), Situacao = tabela.Linhas[0], ContadorProducao = 100, Valores = [1, 100, 13.25, 8, 3, double.PositiveInfinity] });

        Assert.Equal(
            new[] { new LeituraExtraPlc(agua, 13.25m), new LeituraExtraPlc(energia, 8m) },
            estado.CamposExtras());
    }

    /// <summary>Leitura montada à mão nos testes (sem os valores por linha) não tem campos extras.</summary>
    [Fact]
    public void CamposExtras_SemOsValoresPorLinha_VemVazio()
    {
        var estado = Estado();
        estado.Processar(Leitura(0, Operando));

        Assert.Empty(estado.CamposExtras());
    }

    [Fact]
    public void LeituraForaDeUtc_Rejeita()
    {
        var amostra = new AmostraPlc { TimestampUtc = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Local), Situacao = Sinal(Operando) };

        Assert.Throws<ArgumentException>(() => Estado().Processar(amostra));
    }

    [Fact]
    public void Configuracao_ComLinhaSemUsarComo_Rejeita_DizendoQuais()
    {
        var erro = Assert.Throws<ArgumentException>(() => new ConfiguracaoColetaPlc(
            TabelaPlcPadrao.SanmartinWeihenstephan(), 1, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90)));

        Assert.Contains("Parada", erro.Message);
        Assert.Contains("Ociosa", erro.Message);
    }

    [Theory]
    [InlineData(0, 10, 90)]    // multiplicador
    [InlineData(1, -1, 90)]    // Z negativo
    [InlineData(1, 10, 0)]     // sem comunicação
    public void Configuracao_ComNumeroInvalido_Rejeita(int multiplicador, int z, int semComunicacao)
    {
        Assert.Throws<ArgumentException>(() => new ConfiguracaoColetaPlc(
            Tabela, multiplicador, TimeSpan.FromSeconds(z), TimeSpan.FromSeconds(semComunicacao)));
    }
}
