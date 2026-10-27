namespace SmartLine.Core.Interfaces;

/// <summary>
/// Olha se saiu versão nova do Smart Line Scan, para o sistema avisar quem pode atualizar.
///
/// A consulta é à <b>última release</b> de um repositório público de atualizações (só os
/// pacotes, sem código-fonte — ver ATUALIZACAO_REPOSITORIO no .env). Sem internet, o aparelho
/// simplesmente não sabe de nada: devolve o que tem e diz o motivo, sem erro na tela.
///
/// Quem baixa e troca os arquivos é o aplicativo do computador, não o backend — cada máquina
/// atualiza a si mesma (ver a ponte do WebView2 em Form1).
/// </summary>
public interface IAtualizacaoService
{
    /// <param name="forcar">Ignora o que está em cache e pergunta ao GitHub de novo.</param>
    Task<AtualizacaoDto> VerificarAsync(bool forcar = false, CancellationToken cancellationToken = default);

    /// <summary>Versão deste executável ("1.1.0").</summary>
    string VersaoInstalada { get; }
}

/// <param name="VersaoDisponivel">Última publicada; nula quando não deu para consultar.</param>
/// <param name="TemAtualizacao">A disponível é mais nova que a instalada.</param>
/// <param name="Notas">Texto da release, como escrito no GitHub.</param>
/// <param name="Url">Endereço do .zip da release (o que o aplicativo baixa).</param>
/// <param name="Motivo">Por que não deu para consultar (sem internet, repositório errado…).</param>
/// <param name="ConsultadoEm">Quando esta resposta foi buscada no GitHub.</param>
public record AtualizacaoDto(
    string VersaoInstalada,
    string? VersaoDisponivel,
    bool TemAtualizacao,
    string? Notas = null,
    string? Url = null,
    long? TamanhoBytes = null,
    DateTime? PublicadaEm = null,
    string? Motivo = null,
    DateTime? ConsultadoEm = null
);
