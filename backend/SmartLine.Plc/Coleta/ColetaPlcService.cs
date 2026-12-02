using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SmartLine.Core.Coleta;
using SmartLine.Core.Interfaces;
using SmartLine.Core.Plc;

namespace SmartLine.Plc.Coleta;

/// <summary>Ajustes do coletor do PLC. Os padrões são os de produção; os testes desligam o laço.</summary>
public sealed record OpcoesColetaPlc
{
    /// <summary>
    /// Falso = o serviço não roda os ciclos sozinho; quem chama usa
    /// <see cref="ColetaPlcService.CicloAsync"/>. Só para testes, que controlam o relógio.
    /// </summary>
    public bool LacoAutomatico { get; init; } = true;

    /// <summary>De quanto em quanto tempo conferir no banco se há medição nova ou finalizada.</summary>
    public TimeSpan IntervaloSincronizacao { get; init; } = TimeSpan.FromSeconds(5);
}

/// <summary>
/// O coletor do Modo Automático: mantém, para cada medição pelo PLC em andamento, um laço que
/// repete o ciclo de leitura (<see cref="ColetaPlcMaquina"/>). Sobe com o backend.
/// </summary>
/// <remarks>
/// <para>
/// <b>Na subida</b> retoma as medições que estavam abertas (<see cref="IRetomadaColetaPlcService"/>).
/// <b>Depois</b>, a cada <see cref="OpcoesColetaPlc.IntervaloSincronizacao"/>, compara com o banco:
/// medição iniciada ganha um laço, medição finalizada perde o dela.
/// </para>
/// <para>
/// <b>Uma máquina não atrapalha a outra:</b> cada medição tem o seu laço, a sua conexão e a
/// sua trava. PLC desligado ou gravação com erro numa não para as demais.
/// </para>
/// <para>
/// <b>Trava por medição:</b> o ciclo e a finalização nunca rodam ao mesmo tempo na mesma
/// medição, porque <see cref="ColetaPlcMaquina"/> não é thread-safe.
/// </para>
/// </remarks>
public sealed class ColetaPlcService : BackgroundService
{
    private readonly IServiceScopeFactory _escopos;
    private readonly IFabricaFontePlc _fabrica;
    private readonly TimeProvider _tempo;
    private readonly OpcoesColetaIot _opcoes;
    private readonly OpcoesColetaPlc _opcoesPlc;
    private readonly ILogger<ColetaPlcService> _log;

    private readonly ConcurrentDictionary<Guid, Medicao> _medicoes = new();
    private readonly ConcurrentDictionary<Guid, string> _errosAvisados = new();
    private readonly SemaphoreSlim _sincronizando = new(1, 1);
    private readonly TaskCompletionSource _pronto = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <param name="opcoes">Parâmetros globais da coleta, os mesmos do Semi Automático (consolidação, fuso, sem comunicação).</param>
    public ColetaPlcService(
        IServiceScopeFactory escopos,
        IFabricaFontePlc fabrica,
        TimeProvider tempo,
        OpcoesColetaIot opcoes,
        OpcoesColetaPlc opcoesPlc,
        ILogger<ColetaPlcService> log)
    {
        _escopos = escopos;
        _fabrica = fabrica;
        _tempo = tempo;
        _opcoes = opcoes;
        _opcoesPlc = opcoesPlc;
        _log = log;
    }

    /// <summary>Completa quando a retomada da subida terminou (com ou sem medições).</summary>
    public Task Pronto => _pronto.Task;

    /// <summary>Retrato de cada medição que está sendo coletada.</summary>
    public IReadOnlyList<SituacaoColetaPlc> Situacoes() => _medicoes.Values.Select(m => m.Situacao).ToList();

    /// <summary>Retrato da medição de uma máquina; nulo se ela não está sendo coletada.</summary>
    public SituacaoColetaPlc? SituacaoDaMaquina(Guid maquinaLinhaId) =>
        _medicoes.Values.Select(m => m.Situacao).FirstOrDefault(s => s.MaquinaLinhaId == maquinaLinhaId);

    protected override async Task ExecuteAsync(CancellationToken parar)
    {
        try
        {
            await RetomarAsync(parar);
            _pronto.TrySetResult();

            using var relogio = new PeriodicTimer(_opcoesPlc.IntervaloSincronizacao, _tempo);
            do
            {
                try
                {
                    await SincronizarAsync(parar);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _log.LogError(ex, "Coleta do PLC: falha ao conferir as medições em andamento; tenta de novo em instantes.");
                }
            }
            while (await relogio.WaitForNextTickAsync(parar));
        }
        catch (OperationCanceledException) when (parar.IsCancellationRequested)
        {
        }
        finally
        {
            _pronto.TrySetResult();
            await DesligarTudoAsync();
        }
    }

    // ── Retomada ────────────────────────────────────────────────────

    /// <summary>
    /// Retoma as medições que estavam abertas quando o backend parou. Chamado uma vez, na
    /// subida. Se falhar por inteiro, as medições são reconhecidas na conferência seguinte,
    /// só que sem a marcação do tempo fora do ar.
    /// </summary>
    public async Task RetomarAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ColetaPlcRetomada> retomadas;
        try
        {
            await using var escopo = _escopos.CreateAsyncScope();
            retomadas = await escopo.ServiceProvider.GetRequiredService<IRetomadaColetaPlcService>().RetomarAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.LogError(ex, "Coleta do PLC: falha ao retomar as medições em andamento.");
            return;
        }

        var agora = _tempo.GetUtcNow().UtcDateTime;
        foreach (var r in retomadas)
        {
            if (r.Coleta is null)
            {
                AvisarUmaVez(r.AcompanhamentoId, r.Erro ?? "configuração indisponível");
                continue;
            }

            // A retomada já fez as viradas atrasadas: a próxima meia-noite é depois de agora.
            await LigarAsync(r.Coleta, r.SemComunicacaoDesdeUtc, viradaDesdeUtc: agora);
        }

        if (retomadas.Count > 0)
            _log.LogInformation("Coleta do PLC: {Quantidade} medição(ões) retomada(s).", retomadas.Count(r => r.Coleta is not null));
    }

    // ── Conferência com o banco ─────────────────────────────────────

    /// <summary>
    /// Compara com o banco: liga a coleta das medições iniciadas e desliga a das finalizadas.
    /// Roda sozinho a cada poucos segundos; o controller chama logo depois de iniciar uma
    /// medição, para a coleta começar na hora.
    /// </summary>
    public async Task SincronizarAsync(CancellationToken cancellationToken = default)
    {
        await _sincronizando.WaitAsync(cancellationToken);
        try
        {
            await using var escopo = _escopos.CreateAsyncScope();
            var acompanhamentos = escopo.ServiceProvider.GetRequiredService<IAcompanhamentoPlcService>();
            var emAndamento = await acompanhamentos.ListarEmAndamentoAsync(cancellationToken);

            foreach (var id in emAndamento)
            {
                if (_medicoes.ContainsKey(id))
                    continue;

                try
                {
                    var coleta = await acompanhamentos.CarregarAsync(id, cancellationToken);
                    await LigarAsync(coleta, semComunicacaoDesdeUtc: null, viradaDesdeUtc: coleta.IniciadoEmUtc);
                }
                catch (InvalidOperationException ex)
                {
                    AvisarUmaVez(id, ex.Message);
                }
            }

            foreach (var id in _medicoes.Keys.Except(emAndamento).ToList())
                await DesligarAsync(id); // finalizada por outro caminho: não há mais onde gravar
        }
        finally
        {
            _sincronizando.Release();
        }
    }

    // ── Finalizar ───────────────────────────────────────────────────

    /// <summary>
    /// Finaliza a medição: grava o que estava só em memória, fecha a sessão (pelo mesmo serviço
    /// do Semi Automático) e encerra o laço. Se quem pediu não pode finalizar, a coleta segue
    /// como estava.
    /// </summary>
    public async Task<ResultadoFinalizacao> FinalizarAsync(
        Guid acompanhamentoId,
        Guid usuarioId,
        bool podeFinalizarDeOutros,
        CancellationToken cancellationToken = default)
    {
        if (!_medicoes.TryGetValue(acompanhamentoId, out var medicao))
            return await FinalizarNoBancoAsync(acompanhamentoId, usuarioId, podeFinalizarDeOutros, cancellationToken);

        ResultadoFinalizacao resultado;
        await medicao.Trava.WaitAsync(cancellationToken);
        try
        {
            await medicao.Coleta.FecharContasAsync(cancellationToken);
            resultado = await FinalizarNoBancoAsync(acompanhamentoId, usuarioId, podeFinalizarDeOutros, cancellationToken);
        }
        finally
        {
            medicao.Trava.Release();
        }

        if (resultado != ResultadoFinalizacao.SemPermissao)
            await DesligarAsync(acompanhamentoId);

        return resultado;
    }

    private async Task<ResultadoFinalizacao> FinalizarNoBancoAsync(Guid acompanhamentoId, Guid usuarioId, bool podeFinalizarDeOutros, CancellationToken cancellationToken)
    {
        await using var escopo = _escopos.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<IAcompanhamentoService>()
            .FinalizarAsync(acompanhamentoId, usuarioId, podeFinalizarDeOutros, cancellationToken);
    }

    // ── Ciclos ──────────────────────────────────────────────────────

    /// <summary>
    /// Faz um ciclo de uma medição agora. Com <see cref="OpcoesColetaPlc.LacoAutomatico"/>
    /// desligado é assim que os testes fazem o tempo andar.
    /// </summary>
    /// <returns>Falso se a medição não está sendo coletada.</returns>
    public async Task<bool> CicloAsync(Guid acompanhamentoId, CancellationToken cancellationToken = default)
    {
        if (!_medicoes.TryGetValue(acompanhamentoId, out var medicao))
            return false;

        await CicloTravadoAsync(medicao, cancellationToken);
        return true;
    }

    private static async Task CicloTravadoAsync(Medicao medicao, CancellationToken cancellationToken)
    {
        await medicao.Trava.WaitAsync(cancellationToken);
        try
        {
            await medicao.Coleta.CicloAsync(cancellationToken);
        }
        finally
        {
            medicao.Situacao = SituacaoColetaPlc.De(medicao.Coleta);
            medicao.Trava.Release();
        }
    }

    private async Task LacoAsync(Medicao medicao)
    {
        var parar = medicao.Parar.Token;
        string? ultimoErro = null;

        while (!parar.IsCancellationRequested)
        {
            try
            {
                await CicloTravadoAsync(medicao, parar);
                ultimoErro = null;
            }
            catch (OperationCanceledException) when (parar.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Erro de gravação (banco ocupado, disco): o que não foi gravado continua pendente
                // e vai no próximo ciclo. Loga uma vez por mensagem para não encher o log.
                if (ex.Message != ultimoErro)
                {
                    _log.LogError(ex, "Coleta do PLC {AcompanhamentoId}: falha ao gravar; tenta de novo no próximo ciclo.", medicao.Coleta.AcompanhamentoId);
                    ultimoErro = ex.Message;
                }
            }

            try
            {
                await Task.Delay(medicao.Coleta.EsperaAteProximoCiclo, _tempo, parar);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    // ── Ligar e desligar ────────────────────────────────────────────

    private async Task LigarAsync(ColetaPlcCarregada c, DateTime? semComunicacaoDesdeUtc, DateTime viradaDesdeUtc)
    {
        IFontePlc fonte;
        try
        {
            fonte = _fabrica.Criar(c.Conexao, c.Configuracao.Tabela);
        }
        catch (ArgumentException ex)
        {
            AvisarUmaVez(c.AcompanhamentoId, ex.Message);
            return;
        }

        var estado = new EstadoMaquinaPlc(c.Configuracao, c.ContadorProducao, c.ContadorRefugo, semComunicacaoDesdeUtc, c.IniciadoEmUtc);
        var coleta = new ColetaPlcMaquina(c.AcompanhamentoId, c.MaquinaLinhaId, fonte, estado, ComGravadorAsync, _tempo, _opcoes, viradaDesdeUtc);
        var medicao = new Medicao(coleta);

        if (!_medicoes.TryAdd(c.AcompanhamentoId, medicao))
        {
            await coleta.DisposeAsync(); // já estava ligada
            return;
        }

        _errosAvisados.TryRemove(c.AcompanhamentoId, out _);
        _log.LogInformation("Coleta do PLC {AcompanhamentoId}: ligada ({Ip}, DB {Db}).", c.AcompanhamentoId, c.Conexao.Ip, c.Conexao.NumeroDb);

        if (_opcoesPlc.LacoAutomatico)
            medicao.Laco = Task.Run(() => LacoAsync(medicao));
    }

    /// <summary>Para o laço e fecha a conexão. Não grava nada.</summary>
    private async Task DesligarAsync(Guid acompanhamentoId)
    {
        if (!_medicoes.TryRemove(acompanhamentoId, out var medicao))
            return;

        await PararLacoAsync(medicao);
        await medicao.Coleta.DisposeAsync();
        medicao.Parar.Dispose();
        _log.LogInformation("Coleta do PLC {AcompanhamentoId}: desligada.", acompanhamentoId);
    }

    /// <summary>Backend parando: para os laços e grava o que cada medição tinha só em memória.</summary>
    private async Task DesligarTudoAsync()
    {
        foreach (var id in _medicoes.Keys.ToList())
        {
            if (!_medicoes.TryRemove(id, out var medicao))
                continue;

            await PararLacoAsync(medicao);
            try
            {
                await medicao.Coleta.FecharContasAsync();
            }
            catch (Exception ex)
            {
                // Não se perde: a posição do contador guardada é a da última gravação que deu certo.
                _log.LogWarning(ex, "Coleta do PLC {AcompanhamentoId}: não foi possível gravar a produção pendente ao parar; será creditada na retomada.", id);
            }

            await medicao.Coleta.DisposeAsync();
            medicao.Parar.Dispose();
        }
    }

    private static async Task PararLacoAsync(Medicao medicao)
    {
        medicao.Parar.Cancel();
        try
        {
            await medicao.Laco;
        }
        catch
        {
            // O laço já trata os próprios erros; aqui só interessa que ele terminou.
        }
    }

    private async Task ComGravadorAsync(Func<IGravadorColetaPlc, Task> acao)
    {
        await using var escopo = _escopos.CreateAsyncScope();
        await acao(escopo.ServiceProvider.GetRequiredService<IGravadorColetaPlc>());
    }

    /// <summary>Medição que não pôde ser ligada: avisa no log uma vez por motivo, não a cada conferência.</summary>
    private void AvisarUmaVez(Guid acompanhamentoId, string motivo)
    {
        if (_errosAvisados.TryGetValue(acompanhamentoId, out var avisado) && avisado == motivo)
            return;

        _errosAvisados[acompanhamentoId] = motivo;
        _log.LogError("Coleta do PLC {AcompanhamentoId}: não pôde ser ligada: {Motivo}", acompanhamentoId, motivo);
    }

    /// <summary>Uma medição sendo coletada.</summary>
    private sealed class Medicao(ColetaPlcMaquina coleta)
    {
        private volatile SituacaoColetaPlc _situacao = SituacaoColetaPlc.De(coleta);

        public ColetaPlcMaquina Coleta { get; } = coleta;

        /// <summary>Um ciclo ou uma finalização por vez.</summary>
        public SemaphoreSlim Trava { get; } = new(1, 1);

        public CancellationTokenSource Parar { get; } = new();
        public Task Laco { get; set; } = Task.CompletedTask;

        public SituacaoColetaPlc Situacao
        {
            get => _situacao;
            set => _situacao = value;
        }
    }
}
