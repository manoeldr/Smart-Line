using SmartLine.Core.Plc;

namespace SmartLine.Plc.Simulacao;

/// <summary>
/// Leitura de uma máquina a partir do <see cref="PlcSimulado"/>: pega o mesmo trecho do DB que
/// a <c>FonteS7</c> pediria ao PLC e converte com a mesma tabela. O que muda é só de onde vêm
/// os bytes.
/// </summary>
public sealed class FonteSimulada : IFontePlc
{
    private readonly PlcSimulado _plc;
    private readonly string _nome;
    private readonly int _numeroDb;
    private readonly TabelaPlc _tabela;
    private readonly TimeProvider _tempo;
    private readonly int _inicio;
    private readonly int _tamanho;
    private bool _descartada;

    public FonteSimulada(PlcSimulado plc, ConexaoPlc conexao, TabelaPlc tabela, TimeProvider tempo)
    {
        _plc = plc;
        // O "IP" da medição simulada é o nome do PLC no simulador.
        _nome = string.IsNullOrWhiteSpace(conexao.Ip) ? PlcSimulado.NomePadrao : conexao.Ip.Trim();
        _numeroDb = conexao.NumeroDb;
        _tabela = tabela;
        _tempo = tempo;
        (_inicio, _tamanho) = DecodificadorPlc.Faixa(tabela);
    }

    /// <inheritdoc />
    public Task<AmostraPlc> LerAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_descartada, this);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var bloco = _plc.Ler(_nome, _numeroDb, _inicio, _tamanho);
            return Task.FromResult(DecodificadorPlc.Decodificar(_tabela, bloco, _inicio, _tempo.GetUtcNow().UtcDateTime));
        }
        catch (PlcIndisponivelException ex)
        {
            return Task.FromException<AmostraPlc>(ex);
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        _descartada = true;
        return ValueTask.CompletedTask;
    }
}
