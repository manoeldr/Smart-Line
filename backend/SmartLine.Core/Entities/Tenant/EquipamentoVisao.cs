namespace SmartLine.Core.Entities.Tenant;

/// <summary>
/// Uma câmera de um sistema de visão externo. As leituras chegam identificadas pelo
/// <see cref="Codigo"/> (combinado com quem desenvolve o sistema de visão); é o cadastro
/// daqui que diz a qual máquina da linha elas pertencem — o sistema de visão não conhece
/// máquinas, linhas nem sessões do SmartLine.
/// </summary>
public class EquipamentoVisao
{
    public Guid Id { get; set; }

    /// <summary>Ex.: "VISAO-01". Maiúsculo, sem espaços; não se repete no cadastro.</summary>
    public string Codigo { get; set; } = string.Empty;

    /// <summary>Opcional, para achar na lista (ex.: "Câmera da saída da enchedora").</summary>
    public string? Nome { get; set; }

    /// <summary>Máquina da linha que a câmera observa. Nulo = ainda não ligada a nenhuma.</summary>
    public Guid? MaquinaLinhaId { get; set; }

    /// <summary>
    /// Endereço do sistema de visão (ex.: "http://192.168.10.50:8080"), para o SmartLine
    /// chamar o comando de zerar e buscar a imagem. Nulo = só recebe leituras.
    /// </summary>
    public string? EnderecoSistema { get; set; }

    /// <summary>
    /// Chave fornecida pelo sistema de visão para as chamadas do SmartLine até ele. Fica em
    /// texto porque precisa ser enviada; nunca é devolvida pela API.
    /// </summary>
    public string? ChaveSistema { get; set; }

    public DateTime CriadoEm { get; set; }

    // Navegação
    public MaquinaLinha? MaquinaLinha { get; set; }
}
