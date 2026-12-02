using S7.Net;
using SmartLine.Core.Plc;
using S7Plc = S7.Net.Plc;

namespace SmartLine.Plc.S7;

/// <summary>
/// Lê do PLC, por S7 (PUT/GET), os dados da tabela de PLC de uma medição. Uma instância por
/// máquina. A cada leitura busca de uma vez o trecho do DB que cobre todos os endereços da
/// tabela, então status e contadores vêm sempre do mesmo instante.
/// </summary>
/// <remarks>
/// No PLC é preciso: PUT/GET habilitado na CPU, o DB com "acesso otimizado" desligado (senão
/// os endereços não existem) e a porta 102 alcançável.
/// Tabela com dados muito distantes entre si (mais que o tamanho de um pacote do PLC, da ordem
/// de 200 bytes) é lida em mais de uma ida: funciona, mas os dados deixam de ser do mesmo instante.
/// </remarks>
public sealed class FonteS7 : IFontePlc
{
    /// <summary>Curto de propósito: PLC desligado tem de falhar rápido, sem segurar o coletor.</summary>
    private static readonly TimeSpan TempoLimite = TimeSpan.FromSeconds(5);

    private readonly ConexaoPlc _conexao;
    private readonly TabelaPlc _tabela;
    private readonly TimeProvider _tempo;
    private readonly CpuType _cpu;
    private readonly int _inicio;
    private readonly int _tamanho;

    private S7Plc? _plc;
    private bool _descartado;

    /// <param name="tempo">Relógio; os testes fixam o instante da leitura.</param>
    /// <exception cref="ArgumentException">Conexão inválida (IP vazio, DB menor que 1, CPU desconhecida).</exception>
    public FonteS7(ConexaoPlc conexao, TabelaPlc tabela, TimeProvider? tempo = null)
    {
        if (string.IsNullOrWhiteSpace(conexao.Ip))
            throw new ArgumentException("IP do PLC não informado.", nameof(conexao));
        if (conexao.NumeroDb < 1)
            throw new ArgumentException($"Número do DB inválido: {conexao.NumeroDb}.", nameof(conexao));
        if (!Enum.TryParse(conexao.Cpu, ignoreCase: true, out _cpu) || !Enum.IsDefined(_cpu))
            throw new ArgumentException($"Modelo de CPU não reconhecido: \"{conexao.Cpu}\".", nameof(conexao));

        _conexao = conexao;
        _tabela = tabela;
        _tempo = tempo ?? TimeProvider.System;
        (_inicio, _tamanho) = DecodificadorPlc.Faixa(tabela);
    }

    /// <summary>Para log e mensagens: qual PLC é este.</summary>
    public string Descricao => $"{_conexao.Ip}:{_conexao.Porta} DB{_conexao.NumeroDb}";

    /// <inheritdoc />
    public async Task<AmostraPlc> LerAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_descartado, this);

        var plc = await GarantirConexaoAsync(cancellationToken).ConfigureAwait(false);

        byte[] bloco;
        try
        {
            bloco = await plc
                .ReadBytesAsync(DataType.DataBlock, _conexao.NumeroDb, startByteAdr: _inicio, count: _tamanho, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Conexão provavelmente morta: derruba para a próxima leitura reconectar.
            Desconectar();
            throw new PlcIndisponivelException(Descricao, $"Falha ao ler o DB {_conexao.NumeroDb}: {ex.Message}", ex);
        }

        if (bloco.Length < _tamanho)
        {
            Desconectar();
            throw new PlcIndisponivelException(
                Descricao,
                $"Leitura incompleta do DB {_conexao.NumeroDb}: vieram {bloco.Length} bytes a partir do byte {_inicio}, " +
                $"esperados {_tamanho}. Confira se o DB existe, se tem esse tamanho e se o acesso otimizado está desligado.");
        }

        return DecodificadorPlc.Decodificar(_tabela, bloco, _inicio, _tempo.GetUtcNow().UtcDateTime);
    }

    /// <summary>Devolve a conexão aberta, abrindo na primeira vez ou depois de uma queda.</summary>
    private async Task<S7Plc> GarantirConexaoAsync(CancellationToken cancellationToken)
    {
        if (_plc is { IsConnected: true })
            return _plc;

        Desconectar();

        var plc = new S7Plc(_cpu, _conexao.Ip, _conexao.Porta, (short)_conexao.Rack, (short)_conexao.Slot)
        {
            ReadTimeout = (int)TempoLimite.TotalMilliseconds,
            WriteTimeout = (int)TempoLimite.TotalMilliseconds
        };

        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limite.CancelAfter(TempoLimite);

        try
        {
            await plc.OpenAsync(limite.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            FecharSilenciosamente(plc);
            throw; // quem chamou cancelou (backend parando): não é PLC fora do ar
        }
        catch (OperationCanceledException ex)
        {
            FecharSilenciosamente(plc);
            throw new PlcIndisponivelException(Descricao, $"O PLC não respondeu em {TempoLimite.TotalSeconds:0} s.", ex);
        }
        catch (Exception ex)
        {
            FecharSilenciosamente(plc);
            throw new PlcIndisponivelException(
                Descricao,
                $"Não foi possível conectar no PLC: {ex.Message}. Confira o IP, rack e slot, e se PUT/GET está habilitado na CPU.",
                ex);
        }

        _plc = plc;
        return plc;
    }

    private void Desconectar()
    {
        if (_plc is null)
            return;

        FecharSilenciosamente(_plc);
        _plc = null;
    }

    /// <summary>O Plc do S7.Net não tem Dispose() público: Close() é a forma de liberar o socket.</summary>
    private static void FecharSilenciosamente(S7Plc plc)
    {
        try
        {
            plc.Close();
        }
        catch
        {
            // Fechando conexão já quebrada ou nunca aberta: não há o que tratar.
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        if (!_descartado)
        {
            _descartado = true;
            Desconectar();
        }

        return ValueTask.CompletedTask;
    }
}
