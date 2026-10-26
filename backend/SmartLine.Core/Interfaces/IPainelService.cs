namespace SmartLine.Core.Interfaces;

/// <summary>
/// Painel de fábrica: a situação de hoje das linhas **em medição** neste computador, para a tela
/// que abre no navegador da rede sem login (uma TV no corredor, o PC da qualidade). Só leitura e
/// só o dia de hoje — nada de histórico e nenhum dado de cadastro.
///
/// Linha sem nenhuma máquina medindo fica fora: é um painel de medição, não de cadastro. Com
/// nada em andamento, a lista volta vazia e a tela diz isso. As máquinas da linha que entrou
/// aparecem todas, mesmo as sem medição — elas dão o contexto da linha.
///
/// Não calcula nada por conta própria: junta o que o Overview mostra ao vivo (situação de cada
/// máquina e o motivo da parada em curso) com os indicadores da visão Linha do Dashboard, para
/// os números do painel serem exatamente os mesmos das telas do sistema.
/// </summary>
public interface IPainelService
{
    /// <param name="inicio">Começo do dia de hoje (em UTC, como o Dashboard recebe o período).</param>
    /// <param name="fim">Fim do mesmo dia, também em UTC.</param>
    Task<IList<PainelClienteDto>> ObterAsync(DateTime inicio, DateTime fim);
}

/// <summary>Um cliente com pelo menos uma linha em medição (os outros ficam fora do painel).</summary>
public record PainelClienteDto(
    string Id,
    string Nome,
    IList<PainelLinhaDto> Linhas
);

/// <param name="MaquinaReferencia">Máquina de onde vêm os indicadores da linha (a crítica de pior OEE).</param>
public record PainelLinhaDto(
    string Id,
    string Nome,
    double? Oee,
    double Disponibilidade,
    double? Performance,
    double Qualidade,
    int Producao,
    int Refugo,
    double TempoParadoMs,
    int NumParadas,
    string? MaquinaReferencia,
    IList<PainelMaquinaDto> Maquinas
);

/// <param name="Situacao">Rodando, ParadaInterna, ParadaExterna, ParadaPlanejada, SemComunicacao ou SemSessao.</param>
/// <param name="MotivoParada">Motivo da parada em curso; nulo rodando ou em parada ainda sem motivo.</param>
/// <param name="AcompanhamentoId">Coleta Semi Automática em andamento; a API usa para pegar a situação do motor.</param>
/// <param name="SemComunicacaoMinutos">Preenchido pela API: há quantos minutos o WISE não fala.</param>
public record PainelMaquinaDto(
    string Id,
    string Nome,
    bool Critica,
    bool EmMedicao,
    string Situacao,
    string? MotivoParada,
    double? Oee,
    int Producao,
    int Refugo,
    double TempoParadoMs,
    int NumParadas,
    string? AcompanhamentoId = null,
    int? SemComunicacaoMinutos = null
);
