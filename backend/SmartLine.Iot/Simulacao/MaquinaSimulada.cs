using System.Globalization;
using System.Text;
using System.Text.Json;

namespace SmartLine.Iot.Simulacao;

/// <summary>O que a máquina simulada está fazendo.</summary>
public enum CenarioSimulado
{
    /// <summary>Produzindo no ritmo configurado, sensores normais.</summary>
    Rodando,

    /// <summary>Parada; S8 sem presença (falta de garrafas na entrada).</summary>
    FaltaGarrafas,

    /// <summary>Parada; S1 sem presença (abaixo do acúmulo mínimo).</summary>
    AbaixoAcumuloMinimo,

    /// <summary>Parada; S7 com presença contínua (saída de garrafas bloqueada).</summary>
    SaidaGarrafasBloqueada,

    /// <summary>Parada; S4 com presença contínua (saída de caixas/pallets bloqueada).</summary>
    SaidaCaixasBloqueada,

    /// <summary>Parada com todos os sensores normais: vira parada não classificada.</summary>
    ParadaSemCausa,

    /// <summary>WISE desligado ou fora da rede: não publica nada.</summary>
    Desligado
}

/// <summary>Falha de comunicação simulada, por cima do que a máquina está fazendo.</summary>
public enum FalhaComunicacao
{
    /// <summary>Rede caiu: o WISE continua contando, só não publica (na volta, o contador andou).</summary>
    SemRede,

    /// <summary>WISE sem energia: não conta nada e, ao voltar, reinicia com os contadores em zero.</summary>
    SemEnergia
}

/// <summary>
/// Uma máquina com WISE, simulada: guarda contadores e sensores e gera a
/// mensagem MQTT no mesmo formato do WISE-4051 real (ver FormatoWise).
/// </summary>
/// <remarks>
/// Dirigida pelo tempo, não pelo número de mensagens: publicar mais ou menos
/// vezes não muda o que a máquina produziu, só a resolução com que se observa.
/// Guarda os pulsos acumulados em decimal (o ritmo pode mudar no meio: em medição ele
/// segue a velocidade nominal da máquina) e arredonda só na hora de ler.
/// Sensores: 1 = ativo (situação de falha do cenário), 0 = normal, em todos.
/// <para>
/// Esvaziamento: numa máquina de verdade a falta na entrada (S8, S1) só chega ao contador
/// depois que o que está dentro dela sai — o contador anda mais um tempo e para; na volta,
/// demora o mesmo tempo para o produto chegar nele. Bloqueio na saída (S7, S4) e parada sem
/// causa param o contador na hora. Com <c>esvaziamento</c> zero, tudo é imediato.
/// </para>
/// <para>
/// Vários WISE na mesma máquina: o sensor da causa está num deles, mas a máquina é uma. Os
/// outros acompanham com <see cref="SeguirMaquina"/>: a contagem deles para e volta junto,
/// sem mexer nos sensores próprios.
/// </para>
/// </remarks>
public sealed class MaquinaSimulada
{
    private const decimal MaximoContador = 4_294_967_296m; // 2^32: o contador do WISE vira aqui

    private readonly decimal _pulsosPorMinutoPadrao;
    private readonly decimal _percentualRejeito;
    private readonly TimeSpan _esvaziamento;

    // Ritmo atual (pode mudar no meio: em medição o simulador segue a velocidade nominal da
    // máquina). Por isso o que se acumula são pulsos (decimal), não tempo rodando.
    private decimal _pulsosPorMinuto;
    private decimal _pulsos; // pulsos de produção desde o último reinício do WISE
    private DateTime _ultimoAvancoUtc;
    private int _sequencia;

    // Contagem: o contador anda? E quando inverte (esvaziando → para; enchendo → volta a andar).
    private bool _contando = true;
    private DateTime? _trocaContagemUtc;
    private bool _paradaPelaEntrada;

    /// <param name="numero">Identificação (1, 2, 3...), usada no ClientId e no tópico.</param>
    /// <param name="pulsosPorMinuto">Ritmo do contador de produção (S2) rodando.</param>
    /// <param name="percentualRejeito">Pulsos no S3 como percentual da produção.</param>
    /// <param name="inicioUtc">Instante inicial da simulação.</param>
    /// <param name="esvaziamento">Quanto o contador ainda anda depois de uma falta na entrada (e demora a voltar); nulo = imediato.</param>
    public MaquinaSimulada(int numero, double pulsosPorMinuto, double percentualRejeito, DateTime inicioUtc, TimeSpan? esvaziamento = null)
    {
        if (pulsosPorMinuto <= 0) throw new ArgumentOutOfRangeException(nameof(pulsosPorMinuto));
        if (percentualRejeito is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(percentualRejeito));

        Numero = numero;
        _pulsosPorMinutoPadrao = _pulsosPorMinuto = (decimal)pulsosPorMinuto;
        _percentualRejeito = (decimal)percentualRejeito;
        _ultimoAvancoUtc = inicioUtc;
        _esvaziamento = esvaziamento is { } e && e > TimeSpan.Zero ? e : TimeSpan.Zero;
    }

    public int Numero { get; }

    public CenarioSimulado Cenario { get; private set; } = CenarioSimulado.Rodando;

    /// <summary>Falha de comunicação em curso; nula = comunicando.</summary>
    public FalhaComunicacao? Falha { get; private set; }

    /// <summary>Publica? Desligado ou com falha de comunicação não publica.</summary>
    public bool Publica => Cenario != CenarioSimulado.Desligado && Falha is null;

    /// <summary>O contador de produção está andando agora?</summary>
    public bool Contando => _contando;

    /// <summary>Quando a contagem inverte (para de andar, ao esvaziar; volta a andar, ao encher); nulo = nada pendente.</summary>
    public DateTime? TrocaContagemUtc => _trocaContagemUtc;

    /// <summary>Como está a contagem, para a tela: nulo quando não há nada a dizer.</summary>
    public string? SituacaoContagem =>
        _trocaContagemUtc is not null ? (_contando ? "esvaziando" : "enchendo")
        : Cenario == CenarioSimulado.Rodando && !_contando ? "parada pela máquina (outro WISE)"
        : null;

    /// <summary>Começa uma falha de comunicação (a máquina segue no cenário em que está).</summary>
    public void PerderComunicacao(FalhaComunicacao falha, DateTime agoraUtc)
    {
        Avancar(agoraUtc);
        Falha = falha;
    }

    /// <summary>Volta a comunicar. Depois de sem energia, o WISE reiniciou: contadores em zero.</summary>
    public void RecuperarComunicacao(DateTime agoraUtc)
    {
        Avancar(agoraUtc);
        if (Falha == FalhaComunicacao.SemEnergia)
            _pulsos = 0;
        Falha = null;
    }

    /// <summary>Valor atual do contador de produção (S2).</summary>
    public uint ContadorProducao => Contar(_pulsos);

    /// <summary>Valor atual do contador de rejeito (S3).</summary>
    public uint ContadorRejeito => Contar(_pulsos * _percentualRejeito / 100);

    /// <summary>Ritmo do contador agora, em pulsos por minuto.</summary>
    public double PulsosPorMinuto => (double)_pulsosPorMinuto;

    /// <summary>Ritmo do formulário do simulador (o de fora de medição).</summary>
    public double PulsosPorMinutoPadrao => (double)_pulsosPorMinutoPadrao;

    /// <summary>
    /// Troca o ritmo a partir de agora (o que já foi produzido até aqui fica contado no ritmo
    /// antigo). Nulo volta ao ritmo do formulário.
    /// </summary>
    public void DefinirRitmo(double? pulsosPorMinuto, DateTime agoraUtc)
    {
        Avancar(agoraUtc);
        _pulsosPorMinuto = pulsosPorMinuto is { } r && r > 0 ? (decimal)r : _pulsosPorMinutoPadrao;
    }

    /// <summary>Troca o cenário, contabilizando antes o que foi produzido até agora.</summary>
    public void MudarCenario(CenarioSimulado cenario, DateTime agoraUtc)
    {
        Avancar(agoraUtc);
        Cenario = cenario;
        AplicarContagem(cenario, agoraUtc);
    }

    /// <summary>
    /// A máquina em que este WISE está parou ou voltou por causa vista em outro WISE: a contagem
    /// acompanha (com o esvaziamento), os sensores deste ficam como estão.
    /// </summary>
    public void SeguirMaquina(CenarioSimulado cenarioDaMaquina, DateTime agoraUtc)
    {
        if (cenarioDaMaquina == CenarioSimulado.Desligado)
            cenarioDaMaquina = CenarioSimulado.ParadaSemCausa; // a máquina parou; este WISE continua publicando
        Avancar(agoraUtc);
        AplicarContagem(cenarioDaMaquina, agoraUtc);
    }

    // Decide se o contador anda, agora ou daqui a um tempo, conforme a causa.
    private void AplicarContagem(CenarioSimulado cenario, DateTime agoraUtc)
    {
        var rodando = cenario == CenarioSimulado.Rodando;
        var causaNaEntrada = cenario is CenarioSimulado.FaltaGarrafas or CenarioSimulado.AbaixoAcumuloMinimo;

        if (rodando)
        {
            // Parou por falta na entrada: o produto leva o esvaziamento para chegar ao contador.
            // Qualquer outra volta (ou nunca chegou a parar de contar) é imediata.
            if (!_contando && _paradaPelaEntrada && _esvaziamento > TimeSpan.Zero)
                _trocaContagemUtc = agoraUtc + _esvaziamento;
            else
            {
                _contando = true;
                _trocaContagemUtc = null;
            }
        }
        else if (causaNaEntrada && _contando && _esvaziamento > TimeSpan.Zero)
        {
            _trocaContagemUtc = agoraUtc + _esvaziamento; // esvaziando: ainda conta até lá
        }
        else
        {
            _contando = false;
            _trocaContagemUtc = null;
        }
        _paradaPelaEntrada = !rodando && causaNaEntrada;
    }

    /// <summary>Simula o WISE reiniciando: contadores voltam a zero.</summary>
    public void Reiniciar(DateTime agoraUtc)
    {
        Avancar(agoraUtc);
        _pulsos = 0;
    }

    /// <summary>Produz o que o tempo decorrido manda, se estiver rodando.</summary>
    public void Avancar(DateTime agoraUtc)
    {
        if (agoraUtc <= _ultimoAvancoUtc)
            return;

        if (_trocaContagemUtc is { } troca && troca <= agoraUtc)
        {
            Acumular(_ultimoAvancoUtc, troca);
            _contando = !_contando;
            _trocaContagemUtc = null;
            Acumular(troca, agoraUtc);
        }
        else
        {
            Acumular(_ultimoAvancoUtc, agoraUtc);
        }
        _ultimoAvancoUtc = agoraUtc;
    }

    // Sem energia o WISE não conta; sem rede ele continua contando.
    private void Acumular(DateTime deUtc, DateTime ateUtc)
    {
        if (_contando && Falha != FalhaComunicacao.SemEnergia && ateUtc > deUtc)
            _pulsos += (ateUtc - deUtc).Ticks * _pulsosPorMinuto / TimeSpan.TicksPerMinute;
    }

    /// <summary>
    /// Mensagem do WISE neste instante:
    /// <c>{"s":1,"t":"...","q":192,"c":N,"di1":..,...,"di8":..}</c>.
    /// </summary>
    public string GerarPayload(DateTime agoraUtc)
    {
        Avancar(agoraUtc);
        _sequencia++;

        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteNumber("s", 1);
            json.WriteString("t", agoraUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            json.WriteNumber("q", 192);
            json.WriteNumber("c", _sequencia);
            // Sensor ativo (1) = situação de falha do cenário; normal (0) fora dela, em todos os sensores.
            json.WriteBoolean("di1", Cenario == CenarioSimulado.AbaixoAcumuloMinimo);
            json.WriteNumber("di2", ContadorProducao);
            json.WriteNumber("di3", ContadorRejeito);
            json.WriteBoolean("di4", Cenario == CenarioSimulado.SaidaCaixasBloqueada);
            json.WriteNumber("di5", 0);
            json.WriteNumber("di6", 0);
            json.WriteBoolean("di7", Cenario == CenarioSimulado.SaidaGarrafasBloqueada);
            json.WriteBoolean("di8", Cenario == CenarioSimulado.FaltaGarrafas);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    /// <summary>Pulsos acumulados como contador, com a virada em 2^32 do contador real.</summary>
    private static uint Contar(decimal pulsos) => (uint)(Math.Floor(pulsos) % MaximoContador);
}
