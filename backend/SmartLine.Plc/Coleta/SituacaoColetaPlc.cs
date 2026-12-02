using SmartLine.Core.Iot;

namespace SmartLine.Plc.Coleta;

/// <summary>
/// Retrato de uma medição automática depois do último ciclo, para o painel ao vivo.
/// Imutável: o laço da medição troca o retrato inteiro a cada ciclo, e quem lê de outra thread
/// nunca vê um estado pela metade.
/// </summary>
/// <param name="TextoStatus">Texto da tabela para o último status reconhecido; nulo antes da primeira leitura.</param>
/// <param name="ValorStatus">Valor bruto do status na última leitura.</param>
/// <param name="StatusForaDaTabela">O valor lido não está na tabela: complete a tabela de PLC.</param>
/// <param name="FalhasSeguidas">Leituras seguidas sem resposta do PLC; 0 quando a última deu certo.</param>
/// <param name="UltimoErro">Por que a última leitura falhou; nulo quando deu certo.</param>
public sealed record SituacaoColetaPlc(
    Guid AcompanhamentoId,
    Guid MaquinaLinhaId,
    SituacaoMaquina Situacao,
    string? TextoStatus,
    long? ValorStatus,
    bool StatusForaDaTabela,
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
            estado.StatusAtual?.Texto,
            amostra?.Status,
            estado.StatusForaDaTabela,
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
