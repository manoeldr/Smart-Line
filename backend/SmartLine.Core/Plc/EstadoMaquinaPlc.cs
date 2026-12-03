using SmartLine.Core.Coleta;
using SmartLine.Core.Iot;

namespace SmartLine.Core.Plc;

/// <summary>
/// Estado de UMA máquina acompanhada pelo PLC: transforma leituras em eventos de produção,
/// parada e comunicação — os mesmos do Semi Automático (ADR 0006).
/// </summary>
/// <remarks>
/// <para>
/// <b>Puro e não thread-safe</b>, como o <see cref="EstadoMaquinaIot"/>: o tempo entra pelos
/// parâmetros e quem usa garante uma chamada por vez por máquina.
/// </para>
/// <para>
/// <b>Quem manda é o sinal de situação, não o contador.</b> "Rodando" com o contador parado não é
/// parada (máquina lenta fica várias leituras sem contar). Produção que chega com a máquina
/// parada é contada, mas não encerra a parada.
/// </para>
/// <para>
/// <b>Parada</b> = a máquina fica com um sinal de parada ligado, fora de "rodando", por
/// <see cref="ConfiguracaoColetaPlc.TempoDeteccaoParada"/> (Z). O início é o instante em que o
/// sinal mudou, não o da confirmação. Vale a <b>primeira causa</b>: se o sinal mudar com a
/// máquina ainda parada, o motivo não troca. O fim é a leitura que mostrou "rodando" de novo.
/// </para>
/// <para>
/// <b>Nenhum sinal de situação ligado</b> (PLC recém-ligado, ou um estado que a tabela não
/// tem) não é parada nem produção: a situação anterior é mantida e
/// <see cref="SemSinalDeSituacao"/> avisa o painel.
/// </para>
/// <para>
/// <b>Sem comunicação</b> fecha a parada em curso no instante da última leitura e não conta
/// como parada. Na volta, a diferença do contador é a produção feita no intervalo.
/// </para>
/// </remarks>
public sealed class EstadoMaquinaPlc
{
    private readonly ConfiguracaoColetaPlc _config;
    private readonly DateTime? _inicioColetaUtc;

    private long? _contadorProducao;
    private long? _contadorRefugo;
    private DateTime _ultimaAmostraUtc;

    // Sinal de parada visto com a máquina ainda dada como rodando: vira parada se durar Z.
    private LinhaPlc? _candidato;
    private DateTime _candidatoDesdeUtc;
    private DateTime _inicioParadaUtc;

    public SituacaoMaquina Situacao { get; private set; } = SituacaoMaquina.AguardandoPrimeiraAmostra;

    /// <summary>Classificação da parada em curso; nulo quando não está parada.</summary>
    public ClassificacaoParada? ClassificacaoAtual { get; private set; }

    /// <summary>Início da parada em curso; nulo quando não está parada.</summary>
    public DateTime? InicioParadaUtc => Situacao == SituacaoMaquina.Parada ? _inicioParadaUtc : null;

    /// <summary>Última leitura recebida; nulo antes da primeira.</summary>
    public AmostraPlc? UltimaAmostra { get; private set; }

    /// <summary>Último sinal de situação visto ligado (linha da tabela); nulo antes do primeiro.</summary>
    public LinhaPlc? SinalAtual { get; private set; }

    /// <summary>Na última leitura nenhum sinal de situação estava ligado: confira a tabela.</summary>
    public bool SemSinalDeSituacao { get; private set; }

    /// <summary>Último valor bruto do contador de produção (guardado para retomar após reinício).</summary>
    public long? ContadorProducaoBruto => _contadorProducao;

    /// <summary>Último valor bruto do contador de refugo.</summary>
    public long? ContadorRefugoBruto => _contadorRefugo;

    /// <param name="contadorProducaoRestaurado">
    /// Último valor bruto conhecido (backend reiniciado com a coleta em andamento): a primeira
    /// leitura já gera a produção feita enquanto o backend esteve fora. Sem ele, a primeira
    /// leitura só vira referência.
    /// </param>
    /// <param name="semComunicacaoDesdeUtc">
    /// Começa já sem comunicação desde este instante (backend reiniciado). A primeira leitura
    /// emite <see cref="ComunicacaoRestabelecida"/>.
    /// </param>
    /// <param name="inicioColetaUtc">
    /// Quando a coleta foi iniciada. Com ele, se nenhuma leitura chegar em
    /// <see cref="ConfiguracaoColetaPlc.TempoSemComunicacao"/>, a comunicação é dada como
    /// perdida desde o início (PLC desligado, IP ou DB errado).
    /// </param>
    /// <exception cref="ArgumentException">Instante não está em UTC.</exception>
    public EstadoMaquinaPlc(
        ConfiguracaoColetaPlc config,
        long? contadorProducaoRestaurado = null,
        long? contadorRefugoRestaurado = null,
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

        _contadorProducao = contadorProducaoRestaurado;
        _contadorRefugo = contadorRefugoRestaurado;
    }

    /// <summary>
    /// Os campos extras (linhas "só mostrar") como vieram na última leitura, para gravar junto
    /// com a produção. Vazio antes da primeira leitura. Valor que não é número, ou absurdo de
    /// grande (Real estragado no PLC), fica de fora.
    /// </summary>
    public IReadOnlyList<LeituraExtraPlc> CamposExtras()
    {
        var linhas = _config.Tabela.Linhas;
        if (UltimaAmostra is not { } amostra || amostra.Valores.Count != linhas.Count)
            return [];

        var extras = new List<LeituraExtraPlc>();
        for (var i = 0; i < linhas.Count; i++)
        {
            var valor = amostra.Valores[i];
            // O limite é folgado para qualquer medidor e evita estourar a conversão para decimal.
            if (linhas[i].Uso != UsoPlc.SoMostrar || !double.IsFinite(valor) || Math.Abs(valor) > 1e18)
                continue;
            if (_config.CamposPorLinha.TryGetValue(linhas[i].Texto, out var campo))
                extras.Add(new LeituraExtraPlc(campo, (decimal)valor));
        }

        return extras;
    }

    /// <summary>Processa uma leitura do PLC.</summary>
    /// <returns>Eventos em ordem cronológica; vazio se nada mudou.</returns>
    /// <exception cref="ArgumentException">Timestamp não está em UTC.</exception>
    public IReadOnlyList<EventoColeta> Processar(AmostraPlc amostra)
    {
        if (amostra.TimestampUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("Timestamp da leitura precisa estar em UTC.", nameof(amostra));

        var eventos = new List<EventoColeta>();
        var t = amostra.TimestampUtc;

        if (Situacao != SituacaoMaquina.AguardandoPrimeiraAmostra && t < _ultimaAmostraUtc)
            return eventos; // fora de ordem: a mais nova já foi considerada

        // O intervalo desde a leitura anterior pode, sozinho, já ser uma queda de comunicação.
        VerificarComunicacao(t, eventos);

        var voltaDaComunicacao = Situacao == SituacaoMaquina.SemComunicacao;
        var retomando = Situacao is SituacaoMaquina.AguardandoPrimeiraAmostra or SituacaoMaquina.SemComunicacao;

        if (voltaDaComunicacao)
        {
            var contadorVoltou = amostra.ContadorProducao is { } novo && _contadorProducao is { } antigo && novo < antigo;
            eventos.Add(new ComunicacaoRestabelecida(t, ProducaoNaoRecuperada: contadorVoltou));
        }

        _ultimaAmostraUtc = t;
        UltimaAmostra = amostra;

        var garrafas = Incremento(amostra.ContadorProducao, ref _contadorProducao, "Produção", t, eventos);
        var rejeito = Incremento(amostra.ContadorRefugo, ref _contadorRefugo, "Refugo", t, eventos);
        if (garrafas > 0 || rejeito > 0)
            eventos.Add(new ProducaoApurada(t, garrafas, rejeito, SemComunicacao: voltaDaComunicacao));

        if (retomando)
        {
            // Sem histórico para afirmar que estava parada: conta a partir daqui.
            Situacao = SituacaoMaquina.Rodando;
            ClassificacaoAtual = null;
            _candidato = null;
        }

        var sinal = amostra.Situacao;
        SemSinalDeSituacao = sinal is null;

        if (sinal is not null)
        {
            SinalAtual = sinal;

            if (sinal.Uso == UsoPlc.Rodando)
            {
                _candidato = null;
                if (Situacao == SituacaoMaquina.Parada)
                {
                    eventos.Add(new ParadaEncerrada(t));
                    Situacao = SituacaoMaquina.Rodando;
                    ClassificacaoAtual = null;
                }
            }
            else if (Situacao == SituacaoMaquina.Rodando && _candidato is null)
            {
                // Primeira causa: se o sinal mudar antes de voltar a rodar, o motivo não troca.
                _candidato = sinal;
                _candidatoDesdeUtc = t;
            }
        }

        VerificarParada(eventos);
        return eventos;
    }

    /// <summary>
    /// Avança o tempo sem leitura nova: detecta perda de comunicação. O serviço chama
    /// periodicamente e também quando uma leitura falha.
    /// </summary>
    /// <exception cref="ArgumentException">Instante não está em UTC.</exception>
    public IReadOnlyList<EventoColeta> Verificar(DateTime agoraUtc)
    {
        if (agoraUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("Instante precisa estar em UTC.", nameof(agoraUtc));

        var eventos = new List<EventoColeta>();
        VerificarComunicacao(agoraUtc, eventos);
        VerificarParada(eventos);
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

    /// <summary>
    /// Diferença do contador desde a leitura anterior, em garrafas. Contador que voltou para
    /// trás (PLC reiniciado ou zerado) descarta o intervalo e vira a nova referência.
    /// </summary>
    private long Incremento(long? bruto, ref long? anterior, string nome, DateTime t, List<EventoColeta> eventos)
    {
        if (bruto is not { } valor)
            return 0; // a tabela não lê este contador

        long incremento = 0;
        if (anterior is { } antes)
        {
            if (valor >= antes)
                incremento = (valor - antes) * _config.Multiplicador;
            else
                eventos.Add(new ContadorReiniciado(t, nome, antes, valor));
        }

        anterior = valor;
        return incremento;
    }

    private void VerificarComunicacao(DateTime agora, List<EventoColeta> eventos)
    {
        if (Situacao == SituacaoMaquina.SemComunicacao)
            return;

        if (Situacao == SituacaoMaquina.AguardandoPrimeiraAmostra)
        {
            // Nunca chegou nada: sem comunicação desde o início da coleta.
            if (_inicioColetaUtc is { } inicio && agora - inicio >= _config.TempoSemComunicacao)
            {
                eventos.Add(new ComunicacaoPerdida(inicio));
                Situacao = SituacaoMaquina.SemComunicacao;
                _ultimaAmostraUtc = inicio;
            }

            return;
        }

        if (agora - _ultimaAmostraUtc < _config.TempoSemComunicacao)
            return;

        // Perdida desde a última leitura: é até onde há evidência do que a máquina fazia.
        if (Situacao == SituacaoMaquina.Parada)
            eventos.Add(new ParadaEncerrada(_ultimaAmostraUtc));

        eventos.Add(new ComunicacaoPerdida(_ultimaAmostraUtc));
        Situacao = SituacaoMaquina.SemComunicacao;
        ClassificacaoAtual = null;
        _candidato = null;
    }

    private void VerificarParada(List<EventoColeta> eventos)
    {
        // Medido até a última leitura, não até "agora": sem leitura nova não há evidência.
        if (Situacao != SituacaoMaquina.Rodando || _candidato is null)
            return;
        if (_ultimaAmostraUtc - _candidatoDesdeUtc < _config.TempoDeteccaoParada)
            return;

        var motivo = _config.MotivosPorLinha.TryGetValue(_candidato.Texto, out var id) ? id : (Guid?)null;
        var classificacao = new ClassificacaoParada(_candidato.TipoParada!.Value, motivo, null);

        _inicioParadaUtc = _candidatoDesdeUtc;
        Situacao = SituacaoMaquina.Parada;
        ClassificacaoAtual = classificacao;
        _candidato = null;
        eventos.Add(new ParadaIniciada(_inicioParadaUtc, classificacao));
    }
}
