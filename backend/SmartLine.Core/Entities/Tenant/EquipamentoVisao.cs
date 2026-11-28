namespace SmartLine.Core.Entities.Tenant;

/// <summary>
/// Uma câmera de um sistema de visão externo. As leituras chegam identificadas pelo
/// <see cref="Codigo"/> (combinado com quem desenvolve o sistema de visão). A câmera não é de
/// nenhuma máquina: fica num trecho de transporte da linha, e o cadastro daqui diz em qual
/// linha e depois de qual máquina — o sistema de visão não conhece linhas nem máquinas do SmartLine.
/// </summary>
public class EquipamentoVisao
{
    public Guid Id { get; set; }

    /// <summary>Ex.: "VISAO-01". Maiúsculo, sem espaços; não se repete no cadastro.</summary>
    public string Codigo { get; set; } = string.Empty;

    /// <summary>Opcional, para achar na lista (ex.: "Transporte enchedora → rotuladora").</summary>
    public string? Nome { get; set; }

    /// <summary>Linha em que a câmera está. Nulo = ainda não colocada em nenhuma.</summary>
    public Guid? LinhaId { get; set; }

    /// <summary>
    /// Posição na linha: a câmera está no transporte que sai desta máquina. Nulo = no início
    /// da linha (antes da primeira máquina) ou posição não informada.
    /// </summary>
    public Guid? DepoisDaMaquinaLinhaId { get; set; }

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
    public Linha? Linha { get; set; }
    public MaquinaLinha? DepoisDaMaquinaLinha { get; set; }
}
