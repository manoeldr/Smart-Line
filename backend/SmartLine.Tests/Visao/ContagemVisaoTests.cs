using SmartLine.Core.Visao;

namespace SmartLine.Tests.Visao;

/// <summary>Dos contadores acumulados do sistema de visão à quantidade contada por hora.</summary>
public class ContagemVisaoTests
{
    private static readonly DateTime T0 = new(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);

    private static LeituraContada L(int minutos, long emPe, long tombadas) =>
        new(T0.AddMinutes(minutos), new Dictionary<string, long> { ["em_pe"] = emPe, ["tombadas"] = tombadas });

    [Fact]
    public void ContaADiferencaEntreLeituras_SomadaPorHora()
    {
        var e = ContagemVisao.Calcular(L(-1, 100, 1), [L(10, 150, 1), L(50, 220, 3), L(70, 300, 3)]);

        Assert.Equal(3, e.Leituras);
        Assert.Equal(200L, e.Totais["em_pe"]);
        Assert.Equal(2L, e.Totais["tombadas"]);
        Assert.Equal(new[] { T0, T0.AddHours(1) }, e.PorHora.Select(h => h.Hora));
        Assert.Equal(120L, e.PorHora[0].Contadores["em_pe"]);
        Assert.Equal(80L, e.PorHora[1].Contadores["em_pe"]);
        Assert.Equal((T0.AddMinutes(10), T0.AddMinutes(70)), (e.PrimeiraLeituraEm!.Value, e.UltimaLeituraEm!.Value));
    }

    [Fact]
    public void SemLeituraAnterior_APrimeiraEhSoOPontoDePartida()
    {
        // O acumulado da primeira leitura vem de antes de o SmartLine começar a receber.
        var e = ContagemVisao.Calcular(null, [L(0, 184230, 412), L(1, 184330, 413)]);

        Assert.Equal(100L, e.Totais["em_pe"]);
        Assert.Equal(1L, e.Totais["tombadas"]);
    }

    [Fact]
    public void ContadorQueVoltou_FoiZerado_ContaDesdeOZero()
    {
        var e = ContagemVisao.Calcular(L(-1, 1000, 10), [L(1, 1050, 10), L(2, 30, 0), L(3, 80, 1)]);

        Assert.Equal(50L + 30 + 50, e.Totais["em_pe"]);
        Assert.Equal(1L, e.Totais["tombadas"]);
    }

    [Fact]
    public void TipoNovoDeGarrafa_EntraNaContaDesdeQueAparece()
    {
        var comSemTampa = new LeituraContada(T0.AddMinutes(2),
            new Dictionary<string, long> { ["em_pe"] = 120, ["tombadas"] = 1, ["sem_tampa"] = 4 });

        var e = ContagemVisao.Calcular(L(-1, 100, 1), [L(1, 110, 1), comSemTampa]);

        Assert.Equal(20L, e.Totais["em_pe"]);
        Assert.Equal(4L, e.Totais["sem_tampa"]);
    }

    [Fact]
    public void SemLeiturasNoPeriodo_TudoVazio()
    {
        var e = ContagemVisao.Calcular(L(-1, 100, 1), []);

        Assert.Equal(0, e.Leituras);
        Assert.Empty(e.Totais);
        Assert.Empty(e.PorHora);
        Assert.Null(e.PrimeiraLeituraEm);
    }
}
