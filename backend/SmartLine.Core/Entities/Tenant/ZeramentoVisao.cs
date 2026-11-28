namespace SmartLine.Core.Entities.Tenant;

/// <summary>
/// Registro de que alguém mandou o sistema de visão zerar os contadores de um equipamento
/// (botão Zerar). Só é gravado quando o sistema de visão confirmou.
/// </summary>
public class ZeramentoVisao
{
    public Guid Id { get; set; }
    public Guid EquipamentoVisaoId { get; set; }
    public Guid UsuarioId { get; set; }

    /// <summary>Momento em que o sistema de visão confirmou (UTC, relógio do SmartLine).</summary>
    public DateTime Em { get; set; }

    // Navegação
    public EquipamentoVisao EquipamentoVisao { get; set; } = null!;
    public Usuario Usuario { get; set; } = null!;
}
