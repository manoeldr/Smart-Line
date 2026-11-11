using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace SmartLine.Iot.Rede;

/// <summary>
/// Lê a qualidade do sinal Wi‑Fi do WISE pela interface HTTP dele — o mesmo endereço que a
/// página "Wireless Status" do aparelho consulta: <c>GET /wlan_value</c>. Visto na bancada em
/// 11/11/2026: <c>{"Rssi":4,"IWId":"C0-25-2F-0D-C7-02","AMac":"","ISSID":"MANOEL - SANMARTIN"}</c>
/// — o <c>Rssi</c> é o <b>nível</b> de barrinhas da página do WISE (0 a 5), não dBm. O WISE não
/// manda isso pelo MQTT.
/// </summary>
public interface ILeitorSinalWise
{
    /// <param name="enderecoIp">IP já validado, na forma canônica.</param>
    Task<LeituraSinalWise> LerAsync(string enderecoIp, CancellationToken cancellationToken = default);
}

/// <param name="Nivel">Nível do sinal, 0 (nenhum) a 5 (máximo), como as barrinhas da página do WISE. Nulo quando não deu para ler.</param>
/// <param name="Erro">Por que não leu (para o log e o hover da tela); nulo no sucesso.</param>
/// <param name="RespostaBruta">O JSON como veio, só quando o campo não foi reconhecido (para ajustar o leitor).</param>
public sealed record LeituraSinalWise(int? Nivel, string? Erro, string? RespostaBruta = null)
{
    public bool Sucesso => Nivel is not null;
}

public sealed class LeitorSinalWise : ILeitorSinalWise, IDisposable
{
    public const string Caminho = "/wlan_value";

    private readonly OpcoesHttpWise _opcoes;
    private readonly HttpClient _http;

    public LeitorSinalWise(OpcoesHttpWise opcoes)
    {
        _opcoes = opcoes;
        // Rede local: nunca pelo proxy do Windows (ver ZeradorContadoresWise).
        _http = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = opcoes.Timeout };
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"{opcoes.Usuario}:{opcoes.Senha}")));
    }

    public async Task<LeituraSinalWise> LerAsync(string enderecoIp, CancellationToken cancellationToken = default)
    {
        var url = $"http://{enderecoIp}:{_opcoes.Porta}{Caminho}";
        try
        {
            using var resposta = await _http.GetAsync(url, cancellationToken);
            if (resposta.StatusCode == HttpStatusCode.Unauthorized)
                return new LeituraSinalWise(null, "O WISE recusou o usuário e a senha do Smart Line Scan.");
            if (!resposta.IsSuccessStatusCode)
                return new LeituraSinalWise(null, $"O WISE respondeu {(int)resposta.StatusCode} ao pedir o sinal.");

            var corpo = await resposta.Content.ReadAsStringAsync(cancellationToken);
            return Interpretar(corpo);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new LeituraSinalWise(null, $"O WISE não respondeu pela porta {_opcoes.Porta}.");
        }
        catch (HttpRequestException ex)
        {
            return new LeituraSinalWise(null, $"Não foi possível falar com o WISE pela porta {_opcoes.Porta}: {ex.Message}");
        }
    }

    /// <summary>
    /// Acha o sinal no JSON do WISE: o campo <c>Rssi</c> (0 a 5). Por segurança, se o firmware
    /// mudar o nome, aceita qualquer campo com "rssi"/"signal" no nome, em qualquer nível; e se
    /// vier em dBm (negativo), converte para nível (≥ −55: 5, ≥ −65: 4, ≥ −75: 3, ≥ −85: 2, senão 1).
    /// </summary>
    public static LeituraSinalWise Interpretar(string corpo)
    {
        if (string.IsNullOrWhiteSpace(corpo))
            return new LeituraSinalWise(null, "O WISE respondeu vazio ao pedir o sinal.");
        try
        {
            using var doc = JsonDocument.Parse(corpo);
            var valor = Procurar(doc.RootElement);
            if (valor is null)
                return new LeituraSinalWise(null, "O WISE respondeu, mas o campo do sinal não foi reconhecido.", Resumir(corpo));
            return new LeituraSinalWise(NivelDe(valor.Value), null);
        }
        catch (JsonException)
        {
            return new LeituraSinalWise(null, "O WISE respondeu num formato que o SmartLine não reconhece.", Resumir(corpo));
        }
    }

    /// <summary>0 a 5 como veio; dBm (negativo) vira nível; qualquer outra coisa é cortada em 0..5.</summary>
    public static int NivelDe(double valor)
    {
        if (valor < 0)
            return valor >= -55 ? 5 : valor >= -65 ? 4 : valor >= -75 ? 3 : valor >= -85 ? 2 : 1;
        return (int)Math.Clamp(Math.Round(valor), 0, 5);
    }

    private static double? Procurar(JsonElement elemento)
    {
        switch (elemento.ValueKind)
        {
            case JsonValueKind.Object:
                // Primeiro os campos com cara de RSSI neste nível, depois desce
                foreach (var p in elemento.EnumerateObject())
                {
                    var nome = p.Name.ToLowerInvariant();
                    if ((nome.Contains("rssi") || nome.Contains("signal") || nome.Contains("sigstr")) && Numero(p.Value) is { } n)
                        return n;
                }
                foreach (var p in elemento.EnumerateObject())
                    if (Procurar(p.Value) is { } n) return n;
                return null;
            case JsonValueKind.Array:
                foreach (var item in elemento.EnumerateArray())
                    if (Procurar(item) is { } n) return n;
                return null;
            default:
                return null;
        }
    }

    private static double? Numero(JsonElement e) =>
        e.ValueKind == JsonValueKind.Number && e.TryGetDouble(out var d) ? d
        : e.ValueKind == JsonValueKind.String && double.TryParse(e.GetString()?.Replace("dBm", "").Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s) ? s
        : null;

    private static string Resumir(string corpo) => corpo.Length <= 400 ? corpo.Trim() : corpo[..400].Trim() + "…";

    public void Dispose() => _http.Dispose();
}
