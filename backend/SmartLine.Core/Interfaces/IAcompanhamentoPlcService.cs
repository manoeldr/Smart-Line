using SmartLine.Core.Plc;

namespace SmartLine.Core.Interfaces;

/// <summary>
/// Liga a medição automática (pelo PLC) numa máquina e devolve o que o coletor precisa para
/// acompanhá-la. É o par do <see cref="IAcompanhamentoService"/> do Semi Automático, em classes
/// separadas para o WISE não ser afetado.
///
/// Finalizar não está aqui de propósito: <see cref="IAcompanhamentoService.FinalizarAsync"/>
/// trabalha pelo acompanhamento, sem depender de WISE, e serve para os dois modos.
/// </summary>
public interface IAcompanhamentoPlcService
{
    /// <summary>
    /// Inicia a medição automática: valida o pedido, cria na máquina os motivos de parada que
    /// faltam (a partir dos textos da tabela), guarda uma cópia da tabela e da conexão e abre
    /// a sessão do dia em nome de quem iniciou.
    /// </summary>
    Task<ResultadoIniciarAcompanhamento> IniciarAsync(
        Guid usuarioId,
        IniciarAcompanhamentoPlcRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Medições automáticas em andamento (o coletor mantém uma leitura para cada).</summary>
    Task<IReadOnlyList<Guid>> ListarEmAndamentoAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// O que foi guardado ao iniciar, pronto para o coletor: conexão, configuração da
    /// interpretação e os últimos contadores (para retomar depois de reinício).
    /// </summary>
    /// <exception cref="InvalidOperationException">Não existe, não é do PLC ou a configuração guardada não pôde ser lida.</exception>
    Task<ColetaPlcCarregada> CarregarAsync(Guid acompanhamentoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Como foi a última medição automática desta máquina: o Configurar medição abre com isso
    /// preenchido. Nulo se a máquina nunca mediu pelo PLC.
    /// </summary>
    Task<UltimaConfiguracaoPlcDto?> UltimaConfiguracaoAsync(Guid maquinaLinhaId, CancellationToken cancellationToken = default);
}

/// <param name="TabelaPlcId">Tabela de PLC escolhida (Configurações → Tabelas de PLC).</param>
/// <param name="Ip">IP do PLC. Com <paramref name="Simulado"/>, o nome do PLC no simulador.</param>
/// <param name="NumeroDb">O DB onde estão os dados. Nulo = o da tabela.</param>
/// <param name="Multiplicador">Garrafas por unidade contada no PLC (ex.: garrafas por palete).</param>
/// <param name="TempoDeteccaoParadaSegundos">
/// Z: quanto tempo o status precisa ficar fora de "rodando" para virar parada. 0 registra toda parada.
/// </param>
/// <param name="VelocidadeNominal">Nulo = a cadastrada na máquina da linha.</param>
/// <param name="ProducaoInicial">"Produção até então", como no Manual. Nula = 0.</param>
/// <param name="Computador">Computador em que a medição está sendo iniciada; nulo pelo navegador.</param>
/// <param name="Cpu">Nulo = S71500.</param>
/// <param name="Simulado">Usa o simulador de PLC em vez de um PLC na rede.</param>
/// <param name="CamposOpcionais">
/// Textos das linhas não obrigatórias (campos extras) que esta medição vai coletar. Nulo = nenhuma.
/// </param>
public record IniciarAcompanhamentoPlcRequest(
    Guid MaquinaLinhaId,
    Guid TabelaPlcId,
    string? Ip,
    int? NumeroDb = null,
    int Multiplicador = 1,
    int TempoDeteccaoParadaSegundos = LimitesColetaPlc.TempoDeteccaoParadaPadrao,
    decimal? VelocidadeNominal = null,
    decimal? SobreVelocidade = null,
    int? ProducaoInicial = null,
    string? Computador = null,
    int Rack = 0,
    int Slot = 1,
    string? Cpu = null,
    int Porta = 102,
    bool Simulado = false,
    IReadOnlyList<string>? CamposOpcionais = null);

/// <param name="ContadorProducao">Último valor bruto guardado; nulo se ainda não houve leitura.</param>
public sealed record ColetaPlcCarregada(
    Guid AcompanhamentoId,
    Guid MaquinaLinhaId,
    DateTime IniciadoEmUtc,
    ConexaoPlc Conexao,
    ConfiguracaoColetaPlc Configuracao,
    long? ContadorProducao,
    long? ContadorRefugo);

/// <param name="TabelaPlcId">A tabela de mesmo nome, se ainda existir no cadastro; senão nulo.</param>
/// <param name="CamposOpcionais">Campos extras não obrigatórios que aquela medição coletou.</param>
public record UltimaConfiguracaoPlcDto(
    DateTime IniciadoEm,
    string NomeTabela,
    Guid? TabelaPlcId,
    ConexaoPlc Conexao,
    int Multiplicador,
    int TempoDeteccaoParadaSegundos,
    IReadOnlyList<string> CamposOpcionais);

public static class LimitesColetaPlc
{
    /// <summary>Z padrão do Automático (decisão de 02/12/2026). O do Semi Automático é o da máquina da linha.</summary>
    public const int TempoDeteccaoParadaPadrao = 10;

    public const int TempoDeteccaoParadaMaximo = 3600;

    public static readonly IReadOnlyList<string> Cpus = ["S71500", "S71200", "S7300", "S7400"];
}
