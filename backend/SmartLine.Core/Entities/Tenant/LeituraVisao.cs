namespace SmartLine.Core.Entities.Tenant;

/// <summary>
/// Uma leitura recebida de um equipamento de visão, guardada como chegou. Nesta fase o
/// SmartLine só recebe e mostra: nada daqui entra em produção, refugo ou OEE.
/// </summary>
public class LeituraVisao
{
    /// <summary>
    /// O <c>id</c> gerado pelo sistema de visão. Como é a chave da tabela, reenviar a mesma
    /// leitura (fila local depois de uma queda de rede) não duplica nada.
    /// </summary>
    public Guid Id { get; set; }

    public Guid EquipamentoVisaoId { get; set; }

    /// <summary>Momento da contagem no sistema de visão (UTC).</summary>
    public DateTime Horario { get; set; }

    /// <summary>Momento em que o SmartLine gravou (UTC). Longe do horário = leitura que ficou na fila.</summary>
    public DateTime RecebidaEm { get; set; }

    /// <summary>
    /// Os contadores acumulados, em JSON, com todas as chaves recebidas — inclusive as que
    /// o SmartLine ainda não conhece. Ex.: <c>{"em_pe":184230,"tombadas":412}</c>.
    /// </summary>
    public string Contadores { get; set; } = string.Empty;

    // Navegação
    public EquipamentoVisao EquipamentoVisao { get; set; } = null!;
}
