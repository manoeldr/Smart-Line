namespace SmartLine.Core.Plc;

/// <summary>
/// Tabela que acompanha o sistema: o bloco Weihenstephan das máquinas da Sanmartin (endereços
/// e estados levantados no projeto TIA Portal da paletizadora, setembro/2026). Serve de ponto
/// de partida para copiar.
/// </summary>
public static class TabelaPlcPadrao
{
    public const string NomeSanmartin = "Sanmartin – Weihenstephan";

    /// <summary>Onde fica o estado no bloco: WS_Cur_State_00300, um UDInt.</summary>
    private const int ByteDoEstado = 8;

    /// <remarks>
    /// <para>
    /// No bloco, a situação é um número só (UDInt no byte 8) que a FC do PLC muda conforme o
    /// estado: 128 = operando, 8 = falta de produto… Cada estado é uma linha com o mesmo
    /// endereço e o seu valor, igual ao que se vê no TIA Portal.
    /// </para>
    /// <para>
    /// Parada, Preparada e Ociosa ficam sem "usar como": dependem de como a fábrica quer tratar
    /// máquina parada sem falha, e o usuário define ao copiar a tabela.
    /// </para>
    /// </remarks>
    public static TabelaPlc SanmartinWeihenstephan() => new(
        NomeSanmartin,
        15000,
        [
            Estado("Emergência", 4096, UsoPlc.ParadaInterna),
            Estado("Falha do equipamento", 1024, UsoPlc.ParadaInterna),
            Estado("Abortando", 512, UsoPlc.ParadaInterna),
            Estado("Falha externa", 2048, UsoPlc.ParadaExterna),
            Estado("Falta de produto", 8, UsoPlc.ParadaExterna),
            Estado("Acúmulo na saída", 16, UsoPlc.ParadaExterna),
            Estado("Falta na linha ramificada", 32, UsoPlc.ParadaExterna),
            Estado("Acúmulo na linha ramificada", 64, UsoPlc.ParadaExterna),
            Estado("Parada", 1, null),
            Estado("Preparada", 4, null),
            Estado("Ociosa", 32768, null),
            Estado("Partindo", 2, UsoPlc.Rodando),
            Estado("Parando", 256, UsoPlc.Rodando),
            Estado("Operando", 128, UsoPlc.Rodando),
            new LinhaPlc("Total de paletes", true, TipoDadoPlc.UDInt, 52, null, UsoPlc.Producao),
            new LinhaPlc("Velocidade atual", true, TipoDadoPlc.Real, 12, null, UsoPlc.VelocidadeAtual),
            new LinhaPlc("Velocidade de projeto", true, TipoDadoPlc.Real, 20, null, UsoPlc.VelocidadeNominal),
            new LinhaPlc("Código da falha", true, TipoDadoPlc.UDInt, 28, null, UsoPlc.CodigoFalha)
        ]);

    private static LinhaPlc Estado(string texto, long valor, UsoPlc? uso) =>
        new(texto, true, TipoDadoPlc.UDInt, ByteDoEstado, null, uso, valor);
}
