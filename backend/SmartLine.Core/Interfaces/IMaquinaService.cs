namespace SmartLine.Core.Interfaces;

public interface IMaquinaService
{
    /// <summary>Motivos internos e externos da máquina mais os planejados da instalação (só ativos).</summary>
    Task<IList<MotivoParadaDto>> GetMotivosParadaAsync(Guid maquinaId);
    /// <summary>Cria um motivo; tipo "Planejada" vai para a lista da instalação (sem máquina).</summary>
    Task<MotivoParadaDto> CriarMotivoParadaAsync(Guid maquinaId, string nome, string tipo);
    /// <summary>Motivo planejado da instalação; se já existir um ativo com o mesmo nome, devolve esse.</summary>
    Task<MotivoParadaDto> CriarMotivoParadaPlanejadoAsync(string nome);
    Task<bool> DeletarMotivoParadaAsync(Guid motivoId);

    // ── Motivos planejados (Configurações → Geral) ──────────────────
    /// <summary>Todos os motivos planejados ativos da instalação, em ordem alfabética.</summary>
    Task<IList<MotivoParadaDto>> ListarPlanejadosAsync();
    /// <summary>Troca o texto de um motivo planejado (o histórico passa a mostrar o nome novo). Nulo se não existe.</summary>
    Task<MotivoParadaDto?> RenomearPlanejadoAsync(Guid motivoId, string nome);
}

public record MotivoParadaDto(
    string Id,
    string Nome,
    string Tipo
);