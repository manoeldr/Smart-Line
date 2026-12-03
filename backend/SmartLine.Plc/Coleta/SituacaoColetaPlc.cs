using SmartLine.Core.Iot;

namespace SmartLine.Plc.Coleta;

/// <summary>
/// Retrato de uma medição automática depois do último ciclo, para o painel ao vivo.
/// Imutável: o laço da medição troca o retrato inteiro a cada ciclo, e quem lê de outra thread
/// nunca vê um estado pela metade.
/// </summary>
/// <param name="TextoStatus">Texto do último sinal de situação visto ligado; nulo antes do primeiro.</param>
/// <param name="SemSinalDeSituacao">Na última leitura nenhum sinal de situação estava ligado: confira a tabela de PLC.</param>
/// <param name="FalhasSeguidas">Leituras seguidas sem resposta do PLC; 0 quando a última deu certo.</param>
/// <param name="UltimoErro">Por que a última leitura falhou; nulo quando deu certo.</param>
public sealed record SituacaoColetaPlc(
    Guid AcompanhamentoId,
    Guid MaquinaLinhaId,
    SituacaoMaquina Situacao,
    string? TextoStatus,
    bool SemSinalDeSituacao,
    DateTime? InicioParadaUtc,
    DateTime? UltimaLeituraUtc,
    long? ContadorProducao,
    long? ContadorRefugo,
    long? CodigoFalha,
    double? VelocidadeAtual,
    double? VelocidadeNominal,
    int FalhasSeguidas,
    string? UltimoErro)
{
    public static SituacaoColetaPlc De(ColetaPlcMaquina coleta)
    {
        var estado = coleta.Estado;
        var amostra = estado.UltimaAmostra;
        return new SituacaoColetaPlc(
            coleta.AcompanhamentoId,
            coleta.MaquinaLinhaId,
            estado.Situacao,
            estado.SinalAtual?.Texto,
            estado.SemSinalDeSituacao,
            estado.InicioParadaUtc,
            amostra?.TimestampUtc,
            estado.ContadorProducaoBruto,
            estado.ContadorRefugoBruto,
            amostra?.CodigoFalha,
            amostra?.VelocidadeAtual,
            amostra?.VelocidadeNominal,
            coleta.FalhasSeguidas,
            coleta.UltimoErro);
    }
}
