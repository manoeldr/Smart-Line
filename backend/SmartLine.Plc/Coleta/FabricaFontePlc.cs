using SmartLine.Core.Plc;
using SmartLine.Plc.S7;
using SmartLine.Plc.Simulacao;

namespace SmartLine.Plc.Coleta;

/// <inheritdoc cref="IFabricaFontePlc"/>
public sealed class FabricaFontePlc : IFabricaFontePlc
{
    private readonly TimeProvider _tempo;
    private readonly PlcSimulado _simulador;

    public FabricaFontePlc(TimeProvider tempo, PlcSimulado simulador)
    {
        _tempo = tempo;
        _simulador = simulador;
    }

    /// <summary>Medição marcada como simulada lê o DB do simulador; as outras, o PLC por S7.</summary>
    public IFontePlc Criar(ConexaoPlc conexao, TabelaPlc tabela) =>
        conexao.Simulado
            ? new FonteSimulada(_simulador, conexao, tabela, _tempo)
            : new FonteS7(conexao, tabela, _tempo);
}
