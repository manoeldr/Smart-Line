using SmartLine.Core.Coleta;
using SmartLine.Core.Enums;
using SmartLine.Core.Iot;
using static SmartLine.Tests.Iot.Cenario;

namespace SmartLine.Tests.Iot;

/// <summary>
/// Uma máquina com mais de um WISE (03/11): cada entrada é "WISE n · canal", a produção soma os
/// contadores marcados de todos, as regras de um WISE só leem os sensores dele e a comunicação
/// é vigiada por aparelho.
/// </summary>
public class EstadoMaquinaIotVariosWiseTests
{
    private static readonly Guid MotivoFaltaNoWise2 = Guid.Parse("00000000-0000-0000-0000-0000000000b8");

    /// <summary>WISE 1: S2 + S8; WISE 2: S2 + S8. Regras: falta de garrafas em cada WISE, com motivos diferentes.</summary>
    private static ConfiguracaoColetaIot ConfigDoisWise(IEnumerable<Regra>? regras = null) => new(
        [
            new(CanalWise.S2), new(CanalWise.S8),
            new(CanalWise.S2, Wise: 2), new(CanalWise.S8, Wise: 2),
        ],
        Z, LimiteComunicacao,
        regras ??
        [
            new(Guid.NewGuid(), 1, [Condicao.EmAlarme(CanalWise.S8)], TipoParada.Externa, MotivoFaltaGarrafas, Wise: 1),
            new(Guid.NewGuid(), 2, [Condicao.EmAlarme(CanalWise.S8)], TipoParada.Externa, MotivoFaltaNoWise2, Wise: 2),
        ]);

    [Fact]
    public void Configuracao_RejeitaWiseForaDaFaixa_EEntradaRepetidaNoMesmoWise()
    {
        Assert.Throws<ArgumentException>(() => new ConfiguracaoColetaIot([new(CanalWise.S2, Wise: 5)], Z, LimiteComunicacao, []));
        Assert.Throws<ArgumentException>(() => new ConfiguracaoColetaIot([new(CanalWise.S2), new(CanalWise.S2, 2, 1)], Z, LimiteComunicacao, []));
        // O mesmo canal em WISE diferentes é normal
        var config = new ConfiguracaoColetaIot([new(CanalWise.S2), new(CanalWise.S2, Wise: 2)], Z, LimiteComunicacao, []);
        Assert.Equal(new[] { 1, 2 }, config.Wises.Order().ToArray());
    }

    [Fact]
    public void Configuracao_DescartaRegrasDeWiseQueNaoEstaNaMedicao()
    {
        var config = new ConfiguracaoColetaIot(
            [new(CanalWise.S2), new(CanalWise.S8)],
            Z, LimiteComunicacao,
            [
                new(Guid.NewGuid(), 1, [Condicao.EmAlarme(CanalWise.S8)], TipoParada.Externa, MotivoFaltaGarrafas, Wise: 1),
                new(Guid.NewGuid(), 2, [Condicao.EmAlarme(CanalWise.S8)], TipoParada.Externa, MotivoFaltaNoWise2, Wise: 2),
            ]);
        Assert.Single(config.Regras);
        Assert.Equal(1, config.Regras[0].Wise);
    }

    [Fact]
    public void Producao_SomaOsContadoresMarcadosDosDoisWise()
    {
        var estado = new EstadoMaquinaIot(ConfigDoisWise());
        estado.Processar(Amostra(0, s2: 1000));
        estado.Processar(Amostra(1, s2: 500, wise: 2));

        var e1 = estado.Processar(Amostra(30, s2: 1100));
        var e2 = estado.Processar(Amostra(31, s2: 540, wise: 2));

        Assert.Equal(100, Assert.IsType<ProducaoApurada>(Assert.Single(e1)).Garrafas);
        Assert.Equal(40, Assert.IsType<ProducaoApurada>(Assert.Single(e2)).Garrafas);
        Assert.Equal(1100u, estado.ContadoresBrutos[new EntradaWise(1, CanalWise.S2)]);
        Assert.Equal(540u, estado.ContadoresBrutos[new EntradaWise(2, CanalWise.S2)]);
    }

    [Fact]
    public void AmostraDeWiseForaDaMedicao_EhIgnorada()
    {
        var estado = new EstadoMaquinaIot(ConfigDoisWise());
        estado.Processar(Amostra(0, s2: 1000));
        Assert.Empty(estado.Processar(Amostra(10, s2: 99999, wise: 3)));
        Assert.DoesNotContain(new EntradaWise(3, CanalWise.S2), estado.ContadoresBrutos.Keys);
    }

    [Fact]
    public void RegraDeUmWise_SoLeOsSensoresDele()
    {
        var estado = new EstadoMaquinaIot(ConfigDoisWise());
        estado.Processar(Amostra(0, s2: 1000));
        estado.Processar(Amostra(0, s2: 500, wise: 2));

        // Falta de garrafas só no WISE 2; o WISE 1 segue normal. Produção parou.
        estado.Processar(Amostra(30, s2: 1000));
        estado.Processar(Amostra(30, s2: 500, faltaGarrafas: true, wise: 2));
        var eventos = estado.Processar(Amostra(70, s2: 1000));

        var parada = Assert.IsType<ParadaIniciada>(Assert.Single(eventos));
        Assert.Equal(MotivoFaltaNoWise2, parada.Classificacao.MotivoParadaId); // a regra do WISE 2, não a do 1
        Assert.Equal(new EntradaWise(2, CanalWise.S8), Assert.Single(estado.SensoresEmFalha()));
    }

    [Fact]
    public void DoisWiseComMotivo_VenceAPrioridadeMenor()
    {
        var estado = new EstadoMaquinaIot(ConfigDoisWise());
        estado.Processar(Amostra(0, s2: 1000));
        estado.Processar(Amostra(0, s2: 500, wise: 2));
        estado.Processar(Amostra(30, s2: 1000, faltaGarrafas: true));
        estado.Processar(Amostra(30, s2: 500, faltaGarrafas: true, wise: 2));

        var eventos = estado.Processar(Amostra(70, s2: 1000, faltaGarrafas: true));

        Assert.Equal(MotivoFaltaGarrafas, Assert.IsType<ParadaIniciada>(Assert.Single(eventos)).Classificacao.MotivoParadaId);
    }

    [Fact]
    public void UmWiseCalado_DeixaAMaquinaSemComunicacao_EVoltaQuandoTodosFalam()
    {
        var estado = new EstadoMaquinaIot(ConfigDoisWise());
        estado.Processar(Amostra(0, s2: 1000));
        estado.Processar(Amostra(0, s2: 500, wise: 2));
        // Só o WISE 1 continua publicando
        estado.Processar(Amostra(30, s2: 1030));
        estado.Processar(Amostra(60, s2: 1060));
        Assert.Empty(estado.WisesCalados(Em(80)));

        // 0 + 90 s: o WISE 2 passou do limite. Perdida desde a última mensagem recebida (a do WISE 1).
        var perda = estado.Verificar(Em(100));
        Assert.Equal(Em(60), Assert.IsType<ComunicacaoPerdida>(Assert.Single(perda)).InstanteUtc);
        Assert.Equal(SituacaoMaquina.SemComunicacao, estado.Situacao);
        Assert.Equal(2, Assert.Single(estado.WisesCalados(Em(100))));

        // O WISE 1 segue falando: a produção dele conta como feita sem comunicação, e a máquina continua sem
        var soUm = estado.Processar(Amostra(120, s2: 1100));
        var producao = Assert.IsType<ProducaoApurada>(Assert.Single(soUm));
        Assert.Equal(40, producao.Garrafas);
        Assert.True(producao.SemComunicacao);
        Assert.Equal(SituacaoMaquina.SemComunicacao, estado.Situacao);

        // O WISE 2 volta: comunicação restabelecida, e o que ele contou no intervalo entra junto
        var volta = estado.Processar(Amostra(130, s2: 560, wise: 2));
        Assert.Collection(volta,
            e => Assert.IsType<ComunicacaoRestabelecida>(e),
            e => Assert.Equal(60, Assert.IsType<ProducaoApurada>(e).Garrafas));
        Assert.Equal(SituacaoMaquina.Rodando, estado.Situacao);
        Assert.Empty(estado.WisesCalados(Em(130)));
    }

    [Fact]
    public void WiseQueNuncaPublicou_ContaComoCaladoDesdeOInicioDaColeta()
    {
        var estado = new EstadoMaquinaIot(ConfigDoisWise(), inicioColetaUtc: Em(0));
        estado.Processar(Amostra(10, s2: 1000)); // só o WISE 1 fala
        Assert.Equal(SituacaoMaquina.Rodando, estado.Situacao);

        var eventos = estado.Verificar(Em(100));

        Assert.IsType<ComunicacaoPerdida>(Assert.Single(eventos));
        Assert.Equal(2, Assert.Single(estado.WisesCalados(Em(100))));
    }

    [Fact]
    public void UmWiseSo_ContinuaComoAntes()
    {
        // Com um WISE, nada muda: as entradas são do WISE 1 e as regras também.
        var estado = new EstadoMaquinaIot(Config());
        estado.Processar(Amostra(0, s2: 0));
        estado.Processar(Amostra(30, s2: 0, faltaGarrafas: true));
        var eventos = estado.Processar(Amostra(70, s2: 0, faltaGarrafas: true));

        Assert.Equal(MotivoFaltaGarrafas, Assert.IsType<ParadaIniciada>(Assert.Single(eventos)).Classificacao.MotivoParadaId);
        Assert.Equal("S8", new EntradaWise(1, CanalWise.S8).Rotulo(1));
        Assert.Equal("WISE 2 · S8", new EntradaWise(2, CanalWise.S8).Rotulo(2));
    }
}
