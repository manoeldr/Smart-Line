namespace SmartLine.Core.Entities.Tenant;

/// <summary>
/// Um dos WISE de uma coleta (03/11: uma máquina pode ter até 4). O número é a posição na
/// máquina (1..4) e identifica as entradas ("WISE 2 · S8"); o IP diz de qual aparelho vêm as
/// mensagens. <see cref="EmUso"/> fica verdadeiro enquanto a coleta está em andamento — é o
/// que garante, no banco, que um WISE mede uma máquina por vez.
/// </summary>
public class AcompanhamentoWise
{
    public Guid Id { get; set; }
    public Guid AcompanhamentoId { get; set; }
    public int Numero { get; set; } = 1;
    public string EnderecoIp { get; set; } = string.Empty;
    public bool EmUso { get; set; } = true;
    public DateTime? UltimaMensagemEm { get; set; }

    public Acompanhamento Acompanhamento { get; set; } = null!;
}
