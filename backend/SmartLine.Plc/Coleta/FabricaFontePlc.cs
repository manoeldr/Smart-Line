using SmartLine.Core.Plc;
using SmartLine.Plc.S7;

namespace SmartLine.Plc.Coleta;

/// <inheritdoc cref="IFabricaFontePlc"/>
public sealed class FabricaFontePlc : IFabricaFontePlc
{
    private readonly TimeProvider _tempo;

    public FabricaFontePlc(TimeProvider tempo)
    {
        _tempo = tempo;
    }

    public IFontePlc Criar(ConexaoPlc conexao, TabelaPlc tabela) =>
        conexao.Simulado
            ? new FonteSemSimulador()
            : new FonteS7(conexao, tabela, _tempo);

    /// <summary>
    /// O simulador de PLC entra numa etapa seguinte. Até lá, medição marcada como simulada
    /// fica "sem comunicação", em vez de derrubar o coletor.
    /// </summary>
    private sealed class FonteSemSimulador : IFontePlc
    {
        public Task<AmostraPlc> LerAsync(CancellationToken cancellationToken = default) =>
            Task.FromException<AmostraPlc>(new PlcIndisponivelException("simulador", "O simulador de PLC ainda não está disponível nesta versão."));

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
