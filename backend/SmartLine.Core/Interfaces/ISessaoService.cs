namespace SmartLine.Core.Interfaces;

public interface ISessaoService
{
    /// <param name="computador">Computador em que a medição está sendo iniciada (nulo pelo navegador).</param>
    Task<SessaoDto?> AbrirAsync(Guid maquinaLinhaId, Guid usuarioId, AbrirSessaoRequest req, string? computador = null);
    Task<bool> FecharAsync(Guid sessaoId);
    Task<SessaoDto?> GetByIdAsync(Guid sessaoId);
    Task<SessaoDto?> EstenderAsync(Guid sessaoId, DateTime novaPrevisaoTermino);
    Task<bool> FinalizarComLeituraAsync(Guid sessaoId, FinalizarSessaoRequest req);
    // Busca a sessão ativa (EmAndamento) do usuário, com tudo já preenchido — permite que a tela
    // de Medição reconstrua o estado inteiro a partir do banco (não só do localStorage do navegador),
    // sobrevivendo a reiniciar o servidor. Só devolve a sessão para o computador em que ela foi
    // iniciada (ou para o servidor): é o que impede o mesmo login, aberto em outra estação, de
    // continuar apontando a medição de lá.
    Task<SessaoAtivaDto?> GetSessaoAtivaDoUsuarioAsync(Guid usuarioId, OrigemDoPedido origem);
}

public record SessaoDto(
    string Id,
    string MaquinaLinhaId,
    string UsuarioId,
    DateTime Inicio,
    DateTime? Fim,
    DateTime? PrevisaoTermino,
    string Status,
    string TipoColeta,
    decimal VelocidadeNominal,
    decimal SobreVelocidade,
    IList<string> CamposSelecionados,
    // Quem iniciou (nome do usuário), para a tabela de medições em andamento
    string? UsuarioNome = null,
    // Em que computador foi iniciada: a tabela mostra, e é lá que ela pode ser operada
    string? IniciadaNoComputador = null
);

/// <param name="Inicio">Quando a medição começou de fato, se a estação gravou sem servidor e só
/// enviou depois; nulo = agora. Nunca fica no futuro.</param>
public record AbrirSessaoRequest(
    decimal VelocidadeNominal,
    decimal SobreVelocidade,
    DateTime? PrevisaoTermino,
    string TipoColeta,
    IList<Guid> CampoMaquinaIds,
    DateTime? Inicio = null
);

/// <param name="Fim">Quando a medição terminou de fato (estação sem servidor); nulo = agora.</param>
public record FinalizarSessaoRequest(
    int ProducaoFinal,
    int RefugoFinal,
    IList<LeituraExtraFinalRequest> Extras,
    DateTime? Fim = null
);

public record LeituraExtraFinalRequest(Guid CampoMaquinaId, decimal Valor);

// ── Retomar sessão ativa ────────────────────────────────────────────

public record SessaoAtivaDto(
    string SessaoId,
    string MaquinaLinhaId,
    string MaquinaId,
    string MaquinaNome,
    bool Critica,
    bool MedeProducao,
    decimal VelocidadeNominal,
    decimal SobreVelocidade,
    string LinhaId,
    string LinhaNome,
    DateTime Inicio,
    DateTime? PrevisaoTermino,
    IList<string> CamposSelecionados,
    string Status, // "Rodando" | "Parada" | "Pausada"
    IList<LeituraReconstruidaDto> Leituras,
    string? ParadaAtivaId,
    DateTime? ParadaAtivaInicio,
    double SegundosTotalParadoMs
);

public record LeituraReconstruidaDto(
    DateTime Hora,
    bool Inicial,
    int? Producao,
    IDictionary<string, decimal> Extras // campoMaquinaId -> valor
);