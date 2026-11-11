using SmartLine.Iot.Rede;

namespace SmartLine.Tests.Iot;

/// <summary>Leitura do nível de sinal no JSON de /wlan_value do WISE.</summary>
public class LeitorSinalWiseTests
{
    [Theory]
    [InlineData("""{"Rssi":4,"IWId":"C0-25-2F-0D-C7-02","AMac":"","ISSID":"MANOEL - SANMARTIN"}""", 4)] // o real, 11/11
    [InlineData("""{"Rssi":0}""", 0)]
    [InlineData("""{"WlanStat":{"Mode":1,"RSSI":"-71 dBm"}}""", 3)] // dBm vira nível
    [InlineData("""{"Items":[{"Ssid":"Fabrica","SignalStrength":-50}]}""", 5)]
    [InlineData("""{"Rssi":9}""", 5)] // fora da escala: corta em 5
    public void AchaONivel_NoCampoRssi_OuParecido(string json, int esperado)
    {
        var leitura = LeitorSinalWise.Interpretar(json);
        Assert.True(leitura.Sucesso, leitura.Erro);
        Assert.Equal(esperado, leitura.Nivel);
    }

    [Theory]
    [InlineData("""{"Mode":1,"Channel":6}""")]
    [InlineData("")]
    [InlineData("isto não é json")]
    public void SemCampoReconhecido_FalhaEGuardaAResposta(string json)
    {
        var leitura = LeitorSinalWise.Interpretar(json);
        Assert.False(leitura.Sucesso);
        Assert.NotNull(leitura.Erro);
        if (json.Length > 0) Assert.Equal(json, leitura.RespostaBruta);
    }
}
