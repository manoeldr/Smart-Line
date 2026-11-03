using SmartLine.Core.Coleta;

namespace SmartLine.Core.Iot;

/// <summary>Situação da máquina vista pela coleta.</summary>
public enum SituacaoMaquina
{
    /// <summary>Coleta iniciada, nenhuma mensagem recebida ainda.</summary>
    AguardandoPrimeiraAmostra,
    Rodando,
    Parada,
    /// <summary>O WISE parou de publicar. Não é parada da máquina.</summary>
    SemComunicacao
}

/// <summary>
/// Estado de UMA máquina acompanhada por WISE: transforma amostras em eventos
/// de produção, parada e comunicação.
/// </summary>
/// <remarks>
/// <para>
/// <b>Puro.</b> Não lê relógio, não acessa banco, não conhece MQTT. O tempo
/// entra pelos parâmetros (<see cref="Processar"/> usa o instante da amostra,
/// <see cref="Verificar"/> recebe o "agora" de quem chama). Isso é o que deixa
/// testar horas de operação em milissegundos e reproduzir qualquer cenário.
/// </para>
/// <para>
/// <b>Não é thread-safe.</b> Quem usa garante uma chamada por vez por máquina
/// (fila por máquina no serviço de coleta).
/// </para>
/// <para>
/// <b>Parada</b> = uma amostra mostra a soma dos contadores de produção marcados
/// sem incremento há <see cref="ConfiguracaoColetaIot.TempoDeteccaoParada"/>.
/// Só amostra confirma parada: se o WISE silenciou, não há evidência de que a
/// máquina parou, e isso vira falta de comunicação (sem parada fantasma). O
/// início é o instante do último incremento, não o da confirmação, então a
/// duração não depende do intervalo de publicação. O fim é o instante da
/// amostra que mostrou produção de novo.
/// </para>
/// <para>
/// <b>Classificação</b>: uma parada é uma só, com a <b>primeira causa</b>
/// identificada. Enquanto está sem motivo, a classificação é refeita a cada
/// amostra e a cada verificação; quando alguma regra bater, sai
/// <see cref="ParadaReclassificada"/> e a causa fica até a máquina voltar a
/// produzir (o sensor normalizar antes da produção voltar, ou outra causa
/// aparecer, não troca o motivo).
/// </para>
/// <para>
/// <b>Sem comunicação</b> fecha a parada em curso no instante da última
/// mensagem e não conta como parada. Na volta, a diferença dos contadores
/// credita a produção feita no intervalo.
/// </para>
/// <para>
/// <b>Vários WISE</b> (03/11): cada entrada é "WISE n · canal". A comunicação é
/// vigiada por WISE — qualquer um em uso calado além do tempo deixa a máquina
/// sem comunicação, e ela só volta quando todos publicarem de novo. A produção
/// feita enquanto só parte dos WISE fala conta como feita sem comunicação. As
/// regras de um WISE só leem os sensores dele.
/// </para>
/// </remarks>
public sealed class EstadoMaquinaIot
{
    private ConfiguracaoColetaIot _config;
    private readonly Dictionary<EntradaWise, uint> _contadores = new();
    private readonly Dictionary<EntradaWise, bool> _estados = new();
    // Última amostra de cada WISE em uso (ausente = nunca publicou nesta coleta)
    private readonly Dictionary<int, DateTime> _ultimaAmostraPorWise = new();

    private DateTime _ultimaAmostraUtc;
    private DateTime _ultimoIncrementoUtc;
    private DateTime _inicioParadaUtc;
    private readonly DateTime? _inicioColetaUtc;

    /// <summary>Situação atual.</summary>
    public SituacaoMaquina Situacao { get; private set; } = SituacaoMaquina.AguardandoPrimeiraAmostra;

    /// <summary>Classificação da parada em curso; nulo fora de parada.</summary>
    public ClassificacaoParada? ClassificacaoAtual { get; private set; }

    /// <summary>Início da parada em curso; nulo fora de parada.</summary>
    public DateTime? InicioParadaUtc => Situacao == SituacaoMaquina.Parada ? _inicioParadaUtc : null;

    /// <summary>Instante da última amostra aceita; nulo antes da primeira.</summary>
    public DateTime? UltimaAmostraUtc =>
        Situacao == SituacaoMaquina.AguardandoPrimeiraAmostra ? null : _ultimaAmostraUtc;

    /// <summary>Último valor bruto de cada sensor de estado lido (para a tela ao vivo).</summary>
    public IReadOnlyDictionary<EntradaWise, bool> EstadosSensores => _estados;

    /// <summary>
    /// Sensores cujo estado atual satisfaz alguma condição de regra do seu WISE — ou seja,
    /// que estão "do lado da falha" segundo as regras (a tela pinta esses). Um sensor sem
    /// regra nunca entra aqui.
    /// </summary>
    public IReadOnlySet<EntradaWise> SensoresEmFalha() =>
        _config.Regras
            .SelectMany(r => r.Condicoes.Select(c => (r.Wise, Condicao: c)))
            .Where(x => x.Condicao.Canal is { } canal
                && _estados.TryGetValue(new EntradaWise(x.Wise, canal), out var bruto)
                && x.Condicao.Tipo switch
                {
                    TipoCondicao.SensorEmAlarme => bruto,
                    TipoCondicao.SensorForaDeAlarme => !bruto,
                    _ => false
                })
            .Select(x => new EntradaWise(x.Wise, x.Condicao.Canal!.Value))
            .ToHashSet();

    /// <summary>
    /// Último valor bruto de cada contador. O serviço grava isto junto da
    /// consolidação para, após reiniciar, retomar com <c>contadoresRestaurados</c>.
    /// </summary>
    public IReadOnlyDictionary<EntradaWise, uint> ContadoresBrutos => _contadores;

    /// <summary>
    /// WISE em uso que estão calados há mais que o tempo sem comunicação (ou que nunca
    /// publicaram desde o início da coleta). Vazio quando todos falam. Para a tela dizer
    /// qual aparelho sumiu.
    /// </summary>
    public IReadOnlySet<int> WisesCalados(DateTime agoraUtc) =>
        _config.Wises.Where(w => Calado(w, agoraUtc)).ToHashSet();

    private bool Calado(int wise, DateTime agora)
    {
        if (_ultimaAmostraPorWise.TryGetValue(wise, out var ultima))
            return agora - ultima > _config.TempoSemComunicacao;
        // Nunca publicou: calado depois do tempo contado do início da coleta (sem início, espera)
        return _inicioColetaUtc is { } inicio && agora - inicio > _config.TempoSemComunicacao;
    }

    /// <summary>Desde quando o WISE calado há mais tempo está sem publicar (o início da perda).</summary>
    private DateTime InicioDoSilencio(IEnumerable<int> calados) =>
        calados.Select(w => _ultimaAmostraPorWise.TryGetValue(w, out var u) ? u : _inicioColetaUtc ?? _ultimaAmostraUtc).Min();

    /// <summary>
    /// Troca regras e tempos no meio da coleta (o usuário salvou a configuração da máquina),
    /// sem perder contadores, sensores nem a parada em curso. Os canais lidos são os da
    /// medição e não mudam. Uma parada em curso ainda sem motivo é classificada de novo com
    /// as regras novas; uma já classificada fica com a primeira causa, como sempre.
    /// </summary>
    /// <param name="agoraUtc">Instante atual, em UTC.</param>
    /// <exception cref="ArgumentException">Instante não está em UTC.</exception>
    public IReadOnlyList<EventoColeta> AtualizarConfiguracao(ConfiguracaoColetaIot nova, DateTime agoraUtc)
    {
        if (agoraUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("Instante precisa estar em UTC.", nameof(agoraUtc));
        _config = nova;

        var eventos = new List<EventoColeta>();
        if (Situacao == SituacaoMaquina.Parada && ClassificacaoAtual is not { EhNaoClassificada: false })
        {
            var classificacao = Classificar(agoraUtc);
            if (!classificacao.EhNaoClassificada)
            {
                ClassificacaoAtual = classificacao;
                eventos.Add(new ParadaReclassificada(agoraUtc, classificacao));
            }
        }
        return eventos;
    }

    /// <param name="config">Configuração da medição.</param>
    /// <param name="contadoresRestaurados">
    /// Últimos valores brutos conhecidos (backend reiniciado com a coleta em
    /// andamento). Com eles, a primeira amostra já gera a produção feita
    /// enquanto o backend esteve fora. Sem eles, a primeira amostra só vira
    /// referência.
    /// </param>
    /// <param name="semComunicacaoDesdeUtc">
    /// Começa já sem comunicação desde este instante (backend reiniciado: o
    /// período fora do ar foi registrado como sem comunicação). A primeira
    /// amostra emite <see cref="ComunicacaoRestabelecida"/>, que fecha esse período.
    /// </param>
    /// <param name="inicioColetaUtc">
    /// Quando a coleta foi iniciada. Com ele, se nenhuma mensagem chegar em
    /// <see cref="ConfiguracaoColetaIot.TempoSemComunicacao"/>, a comunicação é
    /// dada como perdida desde o início (WISE desligado, IP errado, rede fora).
    /// Sem ele, a coleta espera a primeira mensagem indefinidamente.
    /// </param>
    /// <exception cref="ArgumentException">Instante não está em UTC.</exception>
    public EstadoMaquinaIot(
        ConfiguracaoColetaIot config,
        IReadOnlyDictionary<EntradaWise, uint>? contadoresRestaurados = null,
        DateTime? semComunicacaoDesdeUtc = null,
        DateTime? inicioColetaUtc = null)
    {
        _config = config;
        if (inicioColetaUtc is { Kind: not DateTimeKind.Utc })
            throw new ArgumentException("Instante precisa estar em UTC.", nameof(inicioColetaUtc));
        _inicioColetaUtc = inicioColetaUtc;
        if (semComunicacaoDesdeUtc is { } desde)
        {
            if (desde.Kind != DateTimeKind.Utc)
                throw new ArgumentException("Instante precisa estar em UTC.", nameof(semComunicacaoDesdeUtc));
            Situacao = SituacaoMaquina.SemComunicacao;
            _ultimaAmostraUtc = desde;
        }

        if (contadoresRestaurados is not null)
        {
            foreach (var (entrada, valor) in contadoresRestaurados)
            {
                if (_config.Multiplicadores.ContainsKey(entrada))
                    _contadores[entrada] = valor;
            }
        }
    }

    /// <summary>Processa uma mensagem do WISE.</summary>
    /// <returns>Eventos em ordem cronológica; vazio se nada mudou.</returns>
    /// <exception cref="ArgumentException">Timestamp não está em UTC.</exception>
    public IReadOnlyList<EventoColeta> Processar(AmostraWise amostra)
    {
        if (amostra.TimestampUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("Timestamp da amostra precisa estar em UTC.", nameof(amostra));

        var eventos = new List<EventoColeta>();
        var t = amostra.TimestampUtc;

        if (Situacao != SituacaoMaquina.AguardandoPrimeiraAmostra && t < _ultimaAmostraUtc)
            return eventos; // fora de ordem: a mais nova já foi considerada

        if (!_config.Wises.Contains(amostra.Wise))
            return eventos; // WISE que não está nesta medição

        // Só comunicação aqui. A detecção de parada por tempo fica para depois de
        // olhar os contadores: esta amostra pode justamente mostrar produção.
        VerificarComunicacao(t, eventos);

        _ultimaAmostraPorWise[amostra.Wise] = t;
        // Com vários WISE, a comunicação só volta quando TODOS estão falando de novo; até lá a
        // máquina segue sem comunicação e o que este WISE produziu conta como feito sem ela.
        var aindaCalado = Situacao == SituacaoMaquina.SemComunicacao && WisesCalados(t).Count > 0;

        var retomando = !aindaCalado && (Situacao is SituacaoMaquina.AguardandoPrimeiraAmostra or SituacaoMaquina.SemComunicacao);
        // Na volta da comunicação, o que os contadores andaram é a produção feita sem comunicação.
        var voltaDaComunicacao = Situacao == SituacaoMaquina.SemComunicacao;
        if (voltaDaComunicacao && !aindaCalado)
            eventos.Add(new ComunicacaoRestabelecida(t, ProducaoNaoRecuperada: ContadorVoltou(amostra)));

        _ultimaAmostraUtc = t;

        foreach (var (canal, bruto) in amostra.Estados)
        {
            var entrada = new EntradaWise(amostra.Wise, canal);
            if (_config.SensoresLidos.Contains(entrada))
                _estados[entrada] = bruto;
        }

        long garrafas = 0;
        long rejeito = 0;
        var produziu = false;
        foreach (var (canal, bruto) in amostra.Contadores)
        {
            var entrada = new EntradaWise(amostra.Wise, canal);
            if (!_config.Multiplicadores.TryGetValue(entrada, out var multiplicador))
                continue; // canal não marcado na medição

            if (_contadores.TryGetValue(entrada, out var anterior))
            {
                if (bruto >= anterior)
                {
                    var incremento = (long)(bruto - anterior) * multiplicador;
                    if (MapaWise.Definicao(canal).EhContadorProducao)
                    {
                        garrafas += incremento;
                        produziu |= incremento > 0;
                    }
                    else
                    {
                        rejeito += incremento;
                    }
                }
                else
                {
                    eventos.Add(new ContadorReiniciado(t, entrada.Rotulo(_config.Wises.Count), anterior, bruto));
                }
            }

            _contadores[entrada] = bruto;
        }

        if (garrafas > 0 || rejeito > 0)
            eventos.Add(new ProducaoApurada(t, garrafas, rejeito, SemComunicacao: voltaDaComunicacao));

        if (aindaCalado)
        {
            // Parte dos WISE ainda calada: nada de parada nem de marcha até todos voltarem.
            return eventos;
        }

        if (retomando)
        {
            // Sem histórico para afirmar que está parada: conta a partir daqui.
            Situacao = SituacaoMaquina.Rodando;
            ClassificacaoAtual = null;
            _ultimoIncrementoUtc = t;
        }

        if (produziu)
        {
            _ultimoIncrementoUtc = t;
            if (Situacao == SituacaoMaquina.Parada)
            {
                eventos.Add(new ParadaEncerrada(t));
                Situacao = SituacaoMaquina.Rodando;
                ClassificacaoAtual = null;
            }
        }

        VerificarParada(t, eventos);
        return eventos;
    }

    /// <summary>
    /// Avança o tempo sem mensagem nova: detecta perda de comunicação e
    /// reclassifica paradas por tempo. Não abre parada (só amostra abre). O
    /// serviço chama periodicamente (ex.: a cada segundo).
    /// </summary>
    /// <param name="agoraUtc">Instante atual, em UTC.</param>
    /// <exception cref="ArgumentException">Instante não está em UTC.</exception>
    public IReadOnlyList<EventoColeta> Verificar(DateTime agoraUtc)
    {
        if (agoraUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("Instante precisa estar em UTC.", nameof(agoraUtc));

        var eventos = new List<EventoColeta>();
        VerificarComunicacao(agoraUtc, eventos);
        VerificarParada(agoraUtc, eventos);
        return eventos;
    }

    /// <summary>
    /// Encerra a coleta (finalização manual): fecha a parada em curso, se houver.
    /// Depois disso a instância não deve mais ser usada.
    /// </summary>
    public IReadOnlyList<EventoColeta> Encerrar(DateTime agoraUtc)
    {
        var eventos = new List<EventoColeta>();
        if (Situacao == SituacaoMaquina.Parada)
        {
            eventos.Add(new ParadaEncerrada(agoraUtc));
            Situacao = SituacaoMaquina.Rodando;
            ClassificacaoAtual = null;
        }
        return eventos;
    }

    /// <summary>Algum contador marcado na medição voltou para trás (WISE reiniciado ou zerado).</summary>
    private bool ContadorVoltou(AmostraWise amostra) =>
        amostra.Contadores.Any(c =>
            _config.Multiplicadores.ContainsKey(new EntradaWise(amostra.Wise, c.Key))
            && _contadores.TryGetValue(new EntradaWise(amostra.Wise, c.Key), out var anterior)
            && c.Value < anterior);

    private void VerificarComunicacao(DateTime agora, List<EventoColeta> eventos)
    {
        if (Situacao == SituacaoMaquina.SemComunicacao)
            return;

        var calados = WisesCalados(agora);
        if (calados.Count == 0)
            return;

        if (Situacao == SituacaoMaquina.AguardandoPrimeiraAmostra)
        {
            // Nunca chegou nada de algum WISE: sem comunicação desde o início da coleta.
            var inicio = _inicioColetaUtc!.Value; // só há calado sem amostra quando se conhece o início
            eventos.Add(new ComunicacaoPerdida(inicio));
            Situacao = SituacaoMaquina.SemComunicacao;
            _ultimaAmostraUtc = inicio;
            return;
        }

        // Perdida desde a última mensagem recebida: com um WISE só, é a dele; com vários, enquanto
        // outro ainda falava a máquina seguiu com dados, e o buraco começa na última mensagem de todos.
        var desde = Max(InicioDoSilencio(calados), _ultimaAmostraUtc);
        if (Situacao == SituacaoMaquina.Parada)
            eventos.Add(new ParadaEncerrada(desde));

        eventos.Add(new ComunicacaoPerdida(desde));
        Situacao = SituacaoMaquina.SemComunicacao;
        ClassificacaoAtual = null;
    }

    private void VerificarParada(DateTime agora, List<EventoColeta> eventos)
    {
        // Medido até a última amostra, não até "agora": sem amostra nova não há evidência.
        if (Situacao == SituacaoMaquina.Rodando
            && _ultimaAmostraUtc - _ultimoIncrementoUtc >= _config.TempoDeteccaoParada)
        {
            _inicioParadaUtc = _ultimoIncrementoUtc;
            var classificacao = Classificar(agora);
            Situacao = SituacaoMaquina.Parada;
            ClassificacaoAtual = classificacao;
            eventos.Add(new ParadaIniciada(_inicioParadaUtc, classificacao));
        }
        else if (Situacao == SituacaoMaquina.Parada && ClassificacaoAtual is not { EhNaoClassificada: false })
        {
            // Só a parada ainda sem motivo é reclassificada: a primeira causa fica até o fim.
            var classificacao = Classificar(agora);
            if (!classificacao.EhNaoClassificada)
            {
                ClassificacaoAtual = classificacao;
                eventos.Add(new ParadaReclassificada(agora, classificacao));
            }
        }
    }

    private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;

    private ClassificacaoParada Classificar(DateTime agora) =>
        MotorRegras.Classificar(_config.Regras, new ContextoParada(_estados, agora - _inicioParadaUtc));
}
