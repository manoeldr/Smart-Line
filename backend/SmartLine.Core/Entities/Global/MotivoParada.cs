using SmartLine.Core.Enums;

namespace SmartLine.Core.Entities.Global;

/// <summary>
/// Motivo de parada. Interno e externo pertencem a uma máquina do catálogo. Planejado (almoço,
/// setup, troca de turno…) é da instalação inteira: <see cref="MaquinaId"/> nulo, editado em
/// Configurações → Geral (04/11; antes era por máquina e compartilhado pela linha).
/// </summary>
public class MotivoParada
{
    public Guid Id { get; set; }
    /// <summary>Nula no motivo planejado (vale para todas as máquinas).</summary>
    public Guid? MaquinaId { get; set; }
    public string Nome { get; set; } = string.Empty;
    public TipoParada Tipo { get; set; }
    public bool Ativo { get; set; } = true;

    // Navegação
    public Maquina? Maquina { get; set; }
}
