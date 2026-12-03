using SmartLine.Core.Plc;

namespace SmartLine.Core.Entities.Global;

/// <summary>
/// Tabela de PLC cadastrada em Configurações (ADR 0012): o DB e a lista dos dados que o Modo
/// Automático lê de uma família de máquinas. Vale para o sistema inteiro, como o catálogo de
/// máquinas.
///
/// É a forma gravada; as regras ficam no modelo puro <see cref="TabelaPlc"/>
/// (ver <see cref="MapeadorTabelaPlc"/>).
/// </summary>
public class TabelaPlcCadastro
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;

    /// <summary>DB onde os dados estão. Ao iniciar a medição vem preenchido com este número, ajustável.</summary>
    public int NumeroDb { get; set; }

    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    public ICollection<TabelaPlcLinha> Linhas { get; set; } = [];
}

/// <summary>Uma linha da tabela: texto, obrigatório, tipo, endereço e o que o sistema faz com o dado.</summary>
public class TabelaPlcLinha
{
    public Guid Id { get; set; }
    public Guid TabelaPlcId { get; set; }

    /// <summary>Posição na tabela (o usuário arrasta). Entre os sinais de situação é a prioridade.</summary>
    public int Ordem { get; set; }

    public string Texto { get; set; } = string.Empty;

    /// <summary>Falso = campo extra que se escolhe coletar ou não ao iniciar cada medição.</summary>
    public bool Obrigatorio { get; set; }

    public TipoDadoPlc Tipo { get; set; }

    /// <summary>Byte dentro do DB.</summary>
    public int Endereco { get; set; }

    /// <summary>Só para Bool: bit de 0 a 7.</summary>
    public int? Bit { get; set; }

    /// <summary>"Usar como". Nulo = ainda não definido pelo usuário.</summary>
    public UsoPlc? Uso { get; set; }

    /// <summary>Só para sinal de situação lido de um número: o valor que o dado tem nessa situação.</summary>
    public long? Valor { get; set; }

    public TabelaPlcCadastro TabelaPlc { get; set; } = null!;
}
