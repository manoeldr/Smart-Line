namespace SmartLine.Core.Interfaces;

public interface IClienteService
{
    Task<IList<ClienteDto>> GetAllAsync();
    Task<ClienteDto?> GetByIdAsync(Guid id);
    /// <param name="dia">
    /// Filtro por data do Overview (dia no fuso deste computador): cada máquina vem com a sessão
    /// daquele dia (a última que tocou o dia) no lugar da situação de agora; sem sessão no dia,
    /// vem sem OEE. Nulo = situação de agora.
    /// </param>
    Task<IList<LinhaOverviewDto>> GetLinhasAsync(Guid clienteId, DateTime? dia = null);

    /// <summary>
    /// Dias (no fuso deste computador, "yyyy-MM-dd") em que alguma máquina do cliente teve sessão,
    /// Manual ou Semi Automático; a sessão que atravessa dias conta em todos eles. Com
    /// <paramref name="linhaId"/>, só as máquinas daquela linha.
    /// </summary>
    Task<IList<string>> GetDatasComSessaoAsync(Guid clienteId, Guid? linhaId = null);
}

public record ClienteDto(
    string Id,
    string Nome,
    string? Estado,
    bool Ativo
);

public record LinhaOverviewDto(
    string Id,
    string ClienteId,
    string Nome,
    bool Ativo,
    IList<MaquinaLinhaOverviewDto> Maquinas
);

/// <param name="AcompanhamentoId">Coleta automática (Semi Automático) ligada na máquina; nulo no Manual ou sem sessão.</param>
/// <param name="MotivoParadaAtual">Motivo da parada em curso; nulo se rodando ou parada sem motivo.</param>
/// <param name="ParadasSemMotivo">Coleta automática: paradas da sessão do dia ainda sem motivo.</param>
/// <param name="EnderecoIpWise">IP do WISE da coleta Semi Automática em andamento; nulo sem coleta.</param>
/// <param name="SituacaoColeta">
/// Coleta automática, preenchido pela API a partir do motor: Rodando, Parada,
/// SemComunicacao ou AguardandoPrimeiraAmostra.
/// </param>
/// <param name="WiseConectado">Preenchido pela API (broker) quando a máquina tem WISE.</param>
/// <param name="SemComunicacaoMinutos">Preenchido pela API: há quantos minutos está sem comunicação.</param>
/// <param name="SessaoDia">Só com o filtro por data: a sessão daquele dia (nula se não houve).</param>
public record MaquinaLinhaOverviewDto(
    string Id,
    string LinhaId,
    string MaquinaId,
    string MaquinaNome,
    string TipoColeta,
    decimal VelocidadeNominal,
    decimal SobreVelocidade,
    bool Critica,
    bool MedeProducao,
    int Ordem,
    bool Ativo,
    string Status,
    double? Oee,
    bool SessaoAtiva,
    string? SessaoAtivaId,
    DateTime? UltimaSessaoFim,
    string? AcompanhamentoId = null,
    string? MotivoParadaAtual = null,
    int ParadasSemMotivo = 0,
    string? EnderecoIpWise = null,
    string? SituacaoColeta = null,
    bool? WiseConectado = null,
    int? SemComunicacaoMinutos = null,
    SessaoDoDiaDto? SessaoDia = null,
    // Números da mesma sessão de onde sai o OEE (a em andamento, senão a última finalizada), para
    // o card mostrar sempre produção, refugo, rodando e parado — zero quando nunca mediu.
    int Producao = 0,
    int Refugo = 0,
    double TempoRodandoMs = 0,
    double TempoParadoMs = 0,
    /// <summary>Quantidade de WISE dedicados para a máquina do catálogo (abas no iniciar da medição IoT).</summary>
    int QuantidadeWise = 1,
    /// <summary>IPs dos WISE da coleta em andamento, na ordem (vazio sem coleta).</summary>
    IReadOnlyList<string>? EnderecosIpWise = null,
    /// <summary>Descrição da máquina do catálogo (a abreviação, usada como rótulo curto no V-Graph).</summary>
    string? MaquinaDescricao = null,
    /// <summary>
    /// Forma da sessão em andamento (Manual, SemiAutomatico ou Automatico); nulo sem sessão.
    /// Com <c>AcompanhamentoId</c> preenchido, diz se a coleta é do WISE ou do PLC.
    /// </summary>
    string? TipoColetaSessao = null
);

/// <summary>Resumo da sessão de um dia, para o card do Overview com o filtro por data.</summary>
public record SessaoDoDiaDto(
    string SessaoId,
    DateTime Inicio,
    DateTime? Fim,
    bool EmAndamento,
    int Producao,
    int Refugo,
    double TempoRodandoMs,
    double TempoParadoMs
);