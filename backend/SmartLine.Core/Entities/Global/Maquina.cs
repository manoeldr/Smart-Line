namespace SmartLine.Core.Entities.Global;

public class Maquina
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string? Fabricante { get; set; }
    public string? Descricao { get; set; }
    public bool Ativo { get; set; } = true;
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Quantidade de WISE dedicados para a máquina (1 a 4): quantas abas de WISE aparecem nas
    /// regras de classificação e no iniciar da medição IoT (todas com IP obrigatório).
    /// </summary>
    public int QuantidadeWise { get; set; } = 1;

    // Navegação
    public ICollection<MotivoParada> MotivosParada { get; set; } = [];
    public ICollection<TipoMedicao> TiposMedicao { get; set; } = [];
    public ICollection<CampoMaquina> CamposMaquina { get; set; } = [];
}
