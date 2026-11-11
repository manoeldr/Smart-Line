using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SmartLine.Core.Interfaces;

namespace SmartLine.Iot.Rede;

/// <summary>Última leitura de sinal de um WISE, para a tela de Dispositivos IoT.</summary>
/// <param name="Nivel">0 (nenhum) a 5 (máximo), como as barrinhas da página do WISE; nulo quando a última tentativa falhou.</param>
/// <param name="LidoEmUtc">Quando foi a última leitura com sucesso (nulo se nunca leu).</param>
/// <param name="Erro">Motivo da última falha; nulo quando a última leitura deu certo.</param>
public sealed record SinalWiseDto(int? Nivel, DateTime? LidoEmUtc, string? Erro);

/// <summary>
/// Em segundo plano, lê o sinal Wi‑Fi de cada WISE cadastrado a cada minuto e guarda a última
/// leitura em memória (a tela de Dispositivos IoT mostra a coluna Sinal). WISE simulado
/// (127.0.0.x) recebe um valor fixo bom, sem HTTP. Quem mandou o pacote de uma medição não
/// depende disto: é só diagnóstico.
/// </summary>
public sealed class MonitorSinalWise : BackgroundService
{
    public static readonly TimeSpan Intervalo = TimeSpan.FromSeconds(60);
    public const int NivelSimulado = 4;

    private readonly ILeitorSinalWise _leitor;
    private readonly IServiceScopeFactory _escopos;
    private readonly ILogger<MonitorSinalWise> _log;
    private readonly ConcurrentDictionary<string, SinalWiseDto> _sinais = new();
    private readonly HashSet<string> _formatoAvisado = new();

    public MonitorSinalWise(ILeitorSinalWise leitor, IServiceScopeFactory escopos, ILogger<MonitorSinalWise> log)
    {
        _leitor = leitor;
        _escopos = escopos;
        _log = log;
    }

    /// <summary>Última leitura por IP (só dos WISE cadastrados; os outros não são consultados).</summary>
    public IReadOnlyDictionary<string, SinalWiseDto> Sinais() => _sinais;

    protected override async Task ExecuteAsync(CancellationToken parar)
    {
        // Espera o resto subir antes da primeira rodada
        try { await Task.Delay(TimeSpan.FromSeconds(5), parar); } catch (OperationCanceledException) { return; }

        using var relogio = new PeriodicTimer(Intervalo);
        do
        {
            try { await RodadaAsync(parar); }
            catch (OperationCanceledException) when (parar.IsCancellationRequested) { return; }
            catch (Exception ex) { _log.LogWarning(ex, "Leitura do sinal dos WISE falhou nesta rodada."); }
        }
        while (await relogio.WaitForNextTickAsync(parar));
    }

    private async Task RodadaAsync(CancellationToken parar)
    {
        IReadOnlyList<WiseCadastradoDto> cadastrados;
        using (var escopo = _escopos.CreateScope())
            cadastrados = await escopo.ServiceProvider.GetRequiredService<IWiseService>().ListarAsync(parar);

        var ips = cadastrados.Select(w => w.EnderecoIp).ToHashSet();
        foreach (var ip in _sinais.Keys.Where(ip => !ips.Contains(ip)).ToList())
            _sinais.TryRemove(ip, out _); // saiu do cadastro: some da lista

        foreach (var ip in ips)
        {
            parar.ThrowIfCancellationRequested();
            if (ip.StartsWith("127.", StringComparison.Ordinal))
            {
                _sinais[ip] = new SinalWiseDto(NivelSimulado, DateTime.UtcNow, null);
                continue;
            }

            var leitura = await _leitor.LerAsync(ip, parar);
            var anterior = _sinais.GetValueOrDefault(ip);
            if (leitura.Sucesso)
                _sinais[ip] = new SinalWiseDto(leitura.Nivel, DateTime.UtcNow, null);
            else
            {
                _sinais[ip] = new SinalWiseDto(null, anterior?.LidoEmUtc, leitura.Erro);
                // Formato desconhecido: uma vez por IP, a resposta inteira vai para o log (Área do Desenvolvedor)
                if (leitura.RespostaBruta is not null && _formatoAvisado.Add(ip))
                    _log.LogWarning("Sinal do WISE {EnderecoIp}: {Erro} Resposta de {Caminho}: {Resposta}", ip, leitura.Erro, LeitorSinalWise.Caminho, leitura.RespostaBruta);
            }
        }
    }
}
