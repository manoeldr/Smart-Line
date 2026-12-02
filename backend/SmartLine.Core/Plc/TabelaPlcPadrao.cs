namespace SmartLine.Core.Plc;

/// <summary>
/// Tabela que acompanha o sistema: o bloco Weihenstephan das máquinas da Sanmartin
/// (endereços e estados levantados no projeto TIA Portal da paletizadora, setembro/2026).
/// Serve de ponto de partida para copiar.
/// </summary>
public static class TabelaPlcPadrao
{
    public const string NomeSanmartin = "Sanmartin – Weihenstephan";

    /// <remarks>
    /// Ordem dos status = prioridade na leitura por bit: falhas primeiro, rodando por último.
    /// Parada, Preparada e Ociosa ficam sem "conta como": dependem de como a fábrica quer
    /// tratar máquina parada sem falha, e o usuário define ao copiar a tabela.
    /// </remarks>
    public static TabelaPlc SanmartinWeihenstephan() => new(
        NomeSanmartin,
        LeituraStatusPlc.PorBit,
        [
            new PontoPlc(DadoPlc.Status, TipoDadoPlc.UDInt, 8),
            new PontoPlc(DadoPlc.ContadorProducao, TipoDadoPlc.UDInt, 52),
            new PontoPlc(DadoPlc.CodigoFalha, TipoDadoPlc.UDInt, 28),
            new PontoPlc(DadoPlc.VelocidadeAtual, TipoDadoPlc.Real, 12),
            new PontoPlc(DadoPlc.VelocidadeNominal, TipoDadoPlc.Real, 20)
        ],
        [
            new StatusPlc(4096, "Emergência", ContaComoPlc.ParadaInterna),
            new StatusPlc(1024, "Falha do equipamento", ContaComoPlc.ParadaInterna),
            new StatusPlc(512, "Abortando", ContaComoPlc.ParadaInterna),
            new StatusPlc(2048, "Falha externa", ContaComoPlc.ParadaExterna),
            new StatusPlc(8, "Falta de produto", ContaComoPlc.ParadaExterna),
            new StatusPlc(16, "Acúmulo na saída", ContaComoPlc.ParadaExterna),
            new StatusPlc(32, "Falta na linha ramificada", ContaComoPlc.ParadaExterna),
            new StatusPlc(64, "Acúmulo na linha ramificada", ContaComoPlc.ParadaExterna),
            new StatusPlc(1, "Parada", null),
            new StatusPlc(4, "Preparada", null),
            new StatusPlc(32768, "Ociosa", null),
            new StatusPlc(2, "Partindo", ContaComoPlc.Rodando),
            new StatusPlc(256, "Parando", ContaComoPlc.Rodando),
            new StatusPlc(128, "Operando", ContaComoPlc.Rodando)
        ]);
}
