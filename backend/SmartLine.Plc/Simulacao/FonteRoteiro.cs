using SmartLine.Core.Plc;

namespace SmartLine.Plc.Simulacao;

/// <summary>
/// Fonte de leituras combinada de antemão: cada chamada devolve o próximo passo — uma leitura
/// ou uma falha. Serve para testar o coletor sabendo exatamente o que vai acontecer ("na 3ª
/// leitura falta produto, na 5ª o PLC cai, na 8ª volta"). Acabado o roteiro, passa a falhar.
/// </summary>
public sealed class FonteRoteiro : IFontePlc
{
    private readonly Queue<Func<AmostraPlc>> _passos = new();

    /// <summary>Quantas leituras já foram pedidas.</summary>
    public int Leituras { get; private set; }

    public bool Descartada { get; private set; }

    /// <summary>Próximo passo: o PLC responde com esta leitura.</summary>
    public FonteRoteiro Responde(AmostraPlc amostra)
    {
        _passos.Enqueue(() => amostra);
        return this;
    }

    /// <summary>Próximo passo: o PLC não responde.</summary>
    public FonteRoteiro Falha(string motivo = "PLC fora do ar")
    {
        _passos.Enqueue(() => throw new PlcIndisponivelException("roteiro", motivo));
        return this;
    }

    public Task<AmostraPlc> LerAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Descartada, this);
        cancellationToken.ThrowIfCancellationRequested();
        Leituras++;

        if (!_passos.TryDequeue(out var passo))
            return Task.FromException<AmostraPlc>(new PlcIndisponivelException("roteiro", "Roteiro esgotado."));

        try
        {
            return Task.FromResult(passo());
        }
        catch (PlcIndisponivelException ex)
        {
            return Task.FromException<AmostraPlc>(ex);
        }
    }

    public ValueTask DisposeAsync()
    {
        Descartada = true;
        return ValueTask.CompletedTask;
    }
}
