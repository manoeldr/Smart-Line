using SmartLine.Core.Visao;

namespace SmartLine.Core.Interfaces;

/// <summary>
/// Gravação das leituras dos equipamentos de visão. Recebe leituras já conferidas quanto
/// ao formato (isso é da camada de integração); aqui se decide o que depende do banco:
/// equipamento cadastrado e leitura repetida.
/// </summary>
public interface ILeiturasVisaoService
{
    /// <summary>
    /// Grava as leituras novas. Leitura com <c>id</c> já gravado (ou repetido no próprio
    /// lote) conta como repetida; de equipamento não cadastrado, é recusada. As outras são
    /// gravadas mesmo assim.
    /// </summary>
    Task<ResultadoGravacaoLeituras> GravarAsync(IReadOnlyList<LeituraVisaoNova> leituras, CancellationToken cancellationToken = default);

    /// <summary>
    /// Como está cada equipamento agora: os contadores da leitura mais recente, se está sem
    /// comunicação e quem zerou por último. De uma linha — na ordem em que as câmeras estão
    /// nela — ou de todos (nulo).
    /// </summary>
    Task<IReadOnlyList<SituacaoEquipamentoVisaoDto>> SituacaoAsync(Guid? linhaId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Quanto o equipamento contou no período, no total e por hora (ver <see cref="ContagemVisao"/>).
    /// Nulo se o equipamento não existe.
    /// </summary>
    Task<EstatisticasVisaoDto?> EstatisticasAsync(Guid equipamentoId, DateTime inicioUtc, DateTime fimUtc, CancellationToken cancellationToken = default);
}

/// <param name="DepoisDaMaquina">Nome da máquina de onde sai o transporte em que a câmera está; nulo = início da linha.</param>
/// <param name="Contadores">Da leitura mais recente (pelo horário do sistema de visão); nulo se nunca enviou.</param>
/// <param name="UltimaLeituraEm">Horário dessa leitura, pelo relógio do sistema de visão.</param>
/// <param name="RecebidaEm">Quando o SmartLine a recebeu.</param>
/// <param name="SemComunicacao">Nunca enviou, ou a última leitura chegou há mais de 90 segundos.</param>
/// <param name="TemCamera">Tem o endereço do sistema de visão cadastrado: dá para zerar e ver a imagem.</param>
public record SituacaoEquipamentoVisaoDto(
    Guid Id,
    string Codigo,
    string? Nome,
    Guid? LinhaId,
    Guid? DepoisDaMaquinaLinhaId,
    string? DepoisDaMaquina,
    IReadOnlyDictionary<string, long>? Contadores,
    DateTime? UltimaLeituraEm,
    DateTime? RecebidaEm,
    bool SemComunicacao,
    bool TemCamera,
    DateTime? ZeradoEm,
    string? ZeradoPor);

/// <param name="Equipamento">Código na forma canônica (<see cref="LimitesEquipamentoVisao.NormalizarCodigo"/>).</param>
/// <param name="ContadoresJson">Os contadores como recebidos, em JSON.</param>
public record LeituraVisaoNova(Guid Id, string Equipamento, DateTime HorarioUtc, string ContadoresJson);

/// <param name="Id">O <c>id</c> como veio (pode não ser um UUID — às vezes é esse o motivo).</param>
public record LeituraVisaoRecusada(string Id, string Motivo);

public record ResultadoGravacaoLeituras(int Aceitas, int Repetidas, IReadOnlyList<LeituraVisaoRecusada> Recusadas);
