using SmartLine.Core.Coleta;
using SmartLine.Core.Interfaces;
using SmartLine.Core.Plc;

namespace SmartLine.Plc.Coleta;

/// <summary>
/// Executa uma ação com um gravador novo (no backend: um escopo de serviços e uma conexão de
/// banco por operação, como o resto da coleta).
/// </summary>
public delegate Task ComGravador(Func<IGravadorColetaPlc, Task> acao);

/// <summary>
/// A coleta de UMA medição automática em andamento. Cada <see cref="CicloAsync"/> faz uma
/// volta completa: lê o PLC, interpreta, grava o que mudou e, na hora certa, consolida a
/// produção e vira o dia.
/// </summary>
/// <remarks>
/// <para>
/// O tempo não corre aqui dentro: quem chama decide quando fazer o próximo ciclo
/// (<see cref="EsperaAteProximoCiclo"/> diz quanto esperar). Por isso os testes simulam um
/// turno, uma queda do PLC ou uma virada de dia em milissegundos.
/// </para>
/// <para>
/// <b>Não é thread-safe:</b> um ciclo por vez. No backend, o laço da medição é o único que
/// chama.
/// </para>
/// <para>
/// <b>Produção:</b> soma em memória e vai para o banco a cada
/// <see cref="OpcoesColetaIot.IntervaloConsolidacao"/> (5 min, em múltiplos do relógio), junto
/// com a posição do contador. Se o backend cair no meio, o que estava em memória não se perde:
/// na volta, a diferença do contador desde a última gravação é creditada.
/// </para>
/// <para>
/// <b>Falha de leitura</b> não é erro: é tempo passando sem dado novo. Depois do tempo sem
/// comunicação, o <see cref="EstadoMaquinaPlc"/> registra a queda. Falha de <b>gravação</b>
/// sobe para quem chamou; o que não foi gravado continua pendente para o próximo ciclo.
/// </para>
/// </remarks>
public sealed class ColetaPlcMaquina : IAsyncDisposable
{
    /// <summary>Ritmo normal de leitura.</summary>
    public static readonly TimeSpan IntervaloLeitura = TimeSpan.FromSeconds(1);

    /// <summary>Teto da espera entre tentativas com o PLC fora do ar.</summary>
    public static readonly TimeSpan EsperaMaxima = TimeSpan.FromSeconds(30);

    private readonly IFontePlc _fonte;
    private readonly ComGravador _comGravador;
    private readonly TimeProvider _tempo;
    private readonly OpcoesColetaIot _opcoes;

    private ProducaoPendente _pendente;
    private bool _leituraDesdeConsolidacao;
    private DateTime? _ultimaLeituraUtc;
    private DateTime? _ultimaLeituraGuardadaUtc;
    private bool _posicaoInicialGuardada;
    private DateTime _proximaConsolidacaoUtc;
    private DateTime _proximaViradaUtc;

    /// <param name="estado">Já criado com a configuração da medição (e os contadores guardados, numa retomada).</param>
    /// <param name="viradaDesdeUtc">
    /// A partir de quando procurar a próxima meia-noite: o início da medição, ou "agora" numa
    /// retomada que já fez as viradas atrasadas.
    /// </param>
    public ColetaPlcMaquina(
        Guid acompanhamentoId,
        Guid maquinaLinhaId,
        IFontePlc fonte,
        EstadoMaquinaPlc estado,
        ComGravador comGravador,
        TimeProvider tempo,
        OpcoesColetaIot opcoes,
        DateTime viradaDesdeUtc)
    {
        AcompanhamentoId = acompanhamentoId;
        MaquinaLinhaId = maquinaLinhaId;
        Estado = estado;
        _fonte = fonte;
        _comGravador = comGravador;
        _tempo = tempo;
        _opcoes = opcoes;

        _proximaConsolidacaoUtc = ProximoMultiplo(Agora(), opcoes.IntervaloConsolidacao);
        _proximaViradaUtc = CalendarioColeta.ProximaMeiaNoiteUtc(viradaDesdeUtc, opcoes.Fuso);
    }

    public Guid AcompanhamentoId { get; }
    public Guid MaquinaLinhaId { get; }

    /// <summary>Situação da máquina, para o painel ao vivo. Só leitura para quem está de fora.</summary>
    public EstadoMaquinaPlc Estado { get; }

    /// <summary>Leituras seguidas que falharam; zera na primeira que dá certo.</summary>
    public int FalhasSeguidas { get; private set; }

    /// <summary>Por que a última leitura falhou; nulo quando a última deu certo.</summary>
    public string? UltimoErro { get; private set; }

    /// <summary>Produção apurada e ainda não gravada.</summary>
    public ProducaoPendente Pendente => _pendente;

    /// <summary>
    /// Quanto esperar até o próximo ciclo: 1 s normalmente; com o PLC fora do ar, dobra a cada
    /// falha (1, 2, 4, 8, 16 s) até <see cref="EsperaMaxima"/>, para não martelar a rede.
    /// </summary>
    public TimeSpan EsperaAteProximoCiclo => Espera(FalhasSeguidas);

    /// <summary>Espera depois de N falhas seguidas (0 = leitura boa).</summary>
    public static TimeSpan Espera(int falhasSeguidas)
    {
        if (falhasSeguidas <= 1)
            return IntervaloLeitura;

        var segundos = Math.Pow(2, Math.Min(falhasSeguidas - 1, 10)) * IntervaloLeitura.TotalSeconds;
        return TimeSpan.FromSeconds(Math.Min(segundos, EsperaMaxima.TotalSeconds));
    }

    /// <summary>Uma volta: lê, interpreta, grava.</summary>
    /// <returns>Verdadeiro se o PLC respondeu.</returns>
    public async Task<bool> CicloAsync(CancellationToken cancellationToken = default)
    {
        AmostraPlc? amostra = null;
        try
        {
            amostra = await _fonte.LerAsync(cancellationToken).ConfigureAwait(false);
            FalhasSeguidas = 0;
            UltimoErro = null;
        }
        catch (PlcIndisponivelException ex)
        {
            FalhasSeguidas++;
            UltimoErro = ex.Message;
        }

        var agora = Agora();
        var instante = amostra?.TimestampUtc ?? agora;

        // A virada vem antes: o que aconteceu depois da meia-noite já é da sessão do novo dia.
        await VirarSeChegouAHoraAsync(instante).ConfigureAwait(false);

        var eventos = amostra is not null ? Estado.Processar(amostra) : Estado.Verificar(agora);

        foreach (var evento in eventos)
        {
            // A produção normal soma em memória; a feita sem comunicação o gravador grava já, à parte.
            if (evento is ProducaoApurada { SemComunicacao: false } producao)
                _pendente = _pendente.Somar(producao);
        }

        if (eventos.Count > 0)
            await _comGravador(g => g.RegistrarAsync(AcompanhamentoId, eventos, cancellationToken)).ConfigureAwait(false);

        if (amostra is not null)
        {
            _ultimaLeituraUtc = amostra.TimestampUtc;
            _leituraDesdeConsolidacao = true;
        }

        if (agora >= _proximaConsolidacaoUtc)
        {
            await ConsolidarAsync(agora, cancellationToken).ConfigureAwait(false);
            _proximaConsolidacaoUtc = ProximoMultiplo(agora, _opcoes.IntervaloConsolidacao);
        }
        else if (amostra is not null && !_posicaoInicialGuardada)
        {
            // Primeira leitura boa: guarda já de onde o contador partiu, sem esperar os 5 minutos.
            // Se o backend cair antes da primeira consolidação, a retomada tem de onde contar.
            await ConsolidarAsync(agora, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await GuardarUltimaLeituraSeForHoraAsync(cancellationToken).ConfigureAwait(false);
        }

        return amostra is not null;
    }

    /// <summary>
    /// Grava agora o que está pendente, sem esperar os 5 minutos. Chamado antes de finalizar a
    /// medição e quando o backend está parando, para nada ficar só em memória.
    /// </summary>
    public Task FecharContasAsync(CancellationToken cancellationToken = default) =>
        ConsolidarAsync(Agora(), cancellationToken);

    private async Task ConsolidarAsync(DateTime agora, CancellationToken cancellationToken)
    {
        if (_pendente.Vazia && !_leituraDesdeConsolidacao)
            return; // PLC calado: sem produção e sem posição nova

        var pendente = _pendente;
        // Campos extras: o valor da leitura mais recente, só se houve leitura desde a última gravação
        // (PLC calado não repete o valor antigo como se fosse novo).
        var extras = _leituraDesdeConsolidacao ? Estado.CamposExtras() : [];
        await _comGravador(g => g.ConsolidarAsync(AcompanhamentoId, agora, pendente, Posicao(), extras, cancellationToken)).ConfigureAwait(false);

        // Só depois de gravar: se a gravação falhar, o pendente continua aqui para a próxima vez.
        _pendente = ProducaoPendente.Nenhuma;
        _leituraDesdeConsolidacao = false;
        _ultimaLeituraGuardadaUtc = _ultimaLeituraUtc;
        _posicaoInicialGuardada |= _ultimaLeituraUtc is not null;
    }

    /// <summary>Faz as viradas de meia-noite que já passaram, levando o pendente para a sessão que fecha.</summary>
    private async Task VirarSeChegouAHoraAsync(DateTime instante)
    {
        while (instante >= _proximaViradaUtc)
        {
            var virada = _proximaViradaUtc;
            var pendente = _pendente;
            await _comGravador(g => g.VirarDiaAsync(AcompanhamentoId, virada, pendente, Posicao())).ConfigureAwait(false);

            _pendente = ProducaoPendente.Nenhuma;
            _leituraDesdeConsolidacao = false;
            _ultimaLeituraGuardadaUtc = _ultimaLeituraUtc;
            _proximaViradaUtc = CalendarioColeta.ProximaMeiaNoiteUtc(virada, _opcoes.Fuso);
        }
    }

    /// <summary>Entre uma consolidação e outra, guarda só o instante da última leitura, uma vez por minuto.</summary>
    private async Task GuardarUltimaLeituraSeForHoraAsync(CancellationToken cancellationToken)
    {
        if (_ultimaLeituraUtc is not { } ultima)
            return;
        if (_ultimaLeituraGuardadaUtc is { } guardada && ultima - guardada < _opcoes.IntervaloUltimaMensagem)
            return;

        await _comGravador(g => g.GuardarUltimaLeituraAsync(AcompanhamentoId, ultima, cancellationToken)).ConfigureAwait(false);
        _ultimaLeituraGuardadaUtc = ultima;
    }

    private PosicaoColetaPlc Posicao() =>
        new(_ultimaLeituraUtc, Estado.ContadorProducaoBruto, Estado.ContadorRefugoBruto);

    private DateTime Agora() => _tempo.GetUtcNow().UtcDateTime;

    /// <summary>Próximo múltiplo do intervalo depois do instante (11:03 com 5 min → 11:05).</summary>
    private static DateTime ProximoMultiplo(DateTime instanteUtc, TimeSpan intervalo) =>
        new((instanteUtc.Ticks / intervalo.Ticks + 1) * intervalo.Ticks, DateTimeKind.Utc);

    /// <summary>Fecha a conexão com o PLC. Não grava nada: para isso, <see cref="FecharContasAsync"/> antes.</summary>
    public ValueTask DisposeAsync() => _fonte.DisposeAsync();
}
