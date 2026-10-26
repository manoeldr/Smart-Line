namespace SmartLine.Core.Entities.Global;

/// <summary>
/// Caderninho de instalações do suporte, guardado no computador de quem atende (Área do
/// Desenvolvedor → Licença). Serve para não precisar lembrar de cabeça qual MAC é de qual
/// computador do cliente.
///
/// <b>Só o MAC é guardado</b>: a chave de licença e a senha do Desenvolvedor são derivadas dele
/// com o segredo da licença, então são calculadas na hora de mostrar. Nada de senha no banco.
/// </summary>
public class InstalacaoRegistrada
{
    public Guid Id { get; set; }

    /// <summary>Como o suporte reconhece a instalação, ex.: "Cervejaria X — PC servidor".</summary>
    public string Identificacao { get; set; } = string.Empty;

    /// <summary>12 caracteres hexadecimais, sem separadores (o mesmo formato que gera a chave).</summary>
    public string MacAddress { get; set; } = string.Empty;

    public string? Observacoes { get; set; }

    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}
