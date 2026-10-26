using SmartLine.Core.Enums;

namespace SmartLine.Core.Entities.Tenant;

public class Sessao
{
    public Guid Id { get; set; }
    public Guid MaquinaLinhaId { get; set; }
    public Guid UsuarioId { get; set; }
    public DateTime Inicio { get; set; }
    public DateTime? Fim { get; set; }
    public DateTime? PrevisaoTermino { get; set; }
    public StatusSessao Status { get; set; } = StatusSessao.EmAndamento;
    public TipoColeta TipoColeta { get; set; } = TipoColeta.Manual;
    public decimal VelocidadeNominal { get; set; }
    public decimal SobreVelocidade { get; set; } = 0;
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    // Coleta automática (Semi Automático/Automático): acompanhamento ao qual a sessão
    // pertence. Nulo no Manual.
    public Guid? AcompanhamentoId { get; set; }

    // Nulo em sessões anteriores a este campo e enquanto a sessão está em andamento.
    public MotivoFechamentoSessao? MotivoFechamento { get; set; }

    // Nome do computador em que a medição foi iniciada (o aplicativo informa). A medição só é
    // operada de lá ou do servidor — ver IGuardaDeMedicao. Nulo em sessões antigas e nas
    // iniciadas por um navegador, que não tem como dizer em que máquina está.
    public string? IniciadaNoComputador { get; set; }

    // Navegação
    public MaquinaLinha MaquinaLinha { get; set; } = null!;
    public Usuario Usuario { get; set; } = null!;
    public Acompanhamento? Acompanhamento { get; set; }
    public ICollection<Producao> Producoes { get; set; } = [];
    public ICollection<Parada> Paradas { get; set; } = [];
    public ICollection<Medicao> Medicoes { get; set; } = [];
    public ICollection<SessaoCampo> SessoesCampo { get; set; } = [];
    public ICollection<LeituraExtra> LeiturasExtra { get; set; } = [];
}