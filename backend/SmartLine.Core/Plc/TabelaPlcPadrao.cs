namespace SmartLine.Core.Plc;

/// <summary>
/// Tabela que acompanha o sistema: o bloco Weihenstephan das máquinas da Sanmartin (endereços
/// e estados levantados no projeto TIA Portal da paletizadora, setembro/2026). Serve de ponto
/// de partida para copiar.
/// </summary>
public static class TabelaPlcPadrao
{
    public const string NomeSanmartin = "Sanmartin – Weihenstephan";

    /// <remarks>
    /// <para>
    /// No bloco, a situação é um UDInt no byte 8 com um bit por estado (128 = operando,
    /// 8 = falta de produto…). Em big-endian o número ocupa os bytes 8 a 11 e o menos
    /// significativo é o 11, então cada estado vira um Bool: 128 → 11.7, 1024 → 10.2.
    /// </para>
    /// <para>
    /// Ordem = prioridade: falhas primeiro, rodando por último. Parada, Preparada e Ociosa ficam
    /// sem "usar como": dependem de como a fábrica quer tratar máquina parada sem falha, e o
    /// usuário define ao copiar a tabela.
    /// </para>
    /// </remarks>
    public static TabelaPlc SanmartinWeihenstephan() => new(
        NomeSanmartin,
        15000,
        [
            Sinal("Emergência", 10, 4, UsoPlc.ParadaInterna),
            Sinal("Falha do equipamento", 10, 2, UsoPlc.ParadaInterna),
            Sinal("Abortando", 10, 1, UsoPlc.ParadaInterna),
            Sinal("Falha externa", 10, 3, UsoPlc.ParadaExterna),
            Sinal("Falta de produto", 11, 3, UsoPlc.ParadaExterna),
            Sinal("Acúmulo na saída", 11, 4, UsoPlc.ParadaExterna),
            Sinal("Falta na linha ramificada", 11, 5, UsoPlc.ParadaExterna),
            Sinal("Acúmulo na linha ramificada", 11, 6, UsoPlc.ParadaExterna),
            Sinal("Parada", 11, 0, null),
            Sinal("Preparada", 11, 2, null),
            Sinal("Ociosa", 10, 7, null),
            Sinal("Partindo", 11, 1, UsoPlc.Rodando),
            Sinal("Parando", 10, 0, UsoPlc.Rodando),
            Sinal("Operando", 11, 7, UsoPlc.Rodando),
            new LinhaPlc("Total de paletes", true, TipoDadoPlc.UDInt, 52, null, UsoPlc.Producao),
            new LinhaPlc("Velocidade atual", true, TipoDadoPlc.Real, 12, null, UsoPlc.VelocidadeAtual),
            new LinhaPlc("Velocidade de projeto", true, TipoDadoPlc.Real, 20, null, UsoPlc.VelocidadeNominal),
            new LinhaPlc("Código da falha", true, TipoDadoPlc.UDInt, 28, null, UsoPlc.CodigoFalha)
        ]);

    private static LinhaPlc Sinal(string texto, int @byte, int bit, UsoPlc? uso) =>
        new(texto, true, TipoDadoPlc.Bool, @byte, bit, uso);
}
