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
}

/// <param name="Equipamento">Código na forma canônica (<see cref="LimitesEquipamentoVisao.NormalizarCodigo"/>).</param>
/// <param name="ContadoresJson">Os contadores como recebidos, em JSON.</param>
public record LeituraVisaoNova(Guid Id, string Equipamento, DateTime HorarioUtc, string ContadoresJson);

/// <param name="Id">O <c>id</c> como veio (pode não ser um UUID — às vezes é esse o motivo).</param>
public record LeituraVisaoRecusada(string Id, string Motivo);

public record ResultadoGravacaoLeituras(int Aceitas, int Repetidas, IReadOnlyList<LeituraVisaoRecusada> Recusadas);
