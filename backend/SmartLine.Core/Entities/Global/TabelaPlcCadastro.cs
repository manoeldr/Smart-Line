using SmartLine.Core.Plc;

namespace SmartLine.Core.Entities.Global;

/// <summary>
/// Tabela de PLC cadastrada em Configurações (ADR 0012): o que ler de um PLC e como
/// interpretar o status. Vale para o sistema inteiro, como o catálogo de máquinas.
///
/// É a forma gravada; as regras ficam no modelo puro <see cref="TabelaPlc"/>
/// (ver <see cref="MapeadorTabelaPlc"/>). O número do DB não fica aqui: é informado ao
/// iniciar a medição.
/// </summary>
public class TabelaPlcCadastro
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public LeituraStatusPlc LeituraStatus { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    public ICollection<TabelaPlcDado> Dados { get; set; } = [];
    public ICollection<TabelaPlcStatus> Status { get; set; } = [];
}

/// <summary>Uma linha da lista de dados: dado, tipo e endereço.</summary>
public class TabelaPlcDado
{
    public Guid Id { get; set; }
    public Guid TabelaPlcId { get; set; }
    public DadoPlc Dado { get; set; }
    public TipoDadoPlc Tipo { get; set; }

    /// <summary>Byte dentro do DB.</summary>
    public int Endereco { get; set; }

    /// <summary>Só para Bool: bit de 0 a 7.</summary>
    public int? Bit { get; set; }

    public TabelaPlcCadastro TabelaPlc { get; set; } = null!;
}

/// <summary>Uma linha da lista de status: valor, texto e como conta.</summary>
public class TabelaPlcStatus
{
    public Guid Id { get; set; }
    public Guid TabelaPlcId { get; set; }

    /// <summary>Posição na tabela (o usuário arrasta). Na leitura por bit é a prioridade.</summary>
    public int Ordem { get; set; }

    public long Valor { get; set; }
    public string Texto { get; set; } = string.Empty;

    /// <summary>Nulo = ainda não definido pelo usuário.</summary>
    public ContaComoPlc? ContaComo { get; set; }

    public TabelaPlcCadastro TabelaPlc { get; set; } = null!;
}
