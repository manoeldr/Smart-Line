using Microsoft.Extensions.Logging;
using SmartLine.Core.Interfaces;

namespace SmartLine.Integracoes.Visao;

public enum SituacaoRecebimento
{
    /// <summary>Lote processado, mesmo que com leituras recusadas (200).</summary>
    Processado,

    /// <summary>Sem a lista <c>leituras</c>, ou lista vazia (400).</summary>
    CorpoInvalido,

    /// <summary>Mais leituras do que o contrato permite numa chamada (413).</summary>
    LoteGrandeDemais
}

/// <param name="Resposta">Preenchida quando <see cref="SituacaoRecebimento.Processado"/>.</param>
/// <param name="Mensagem">Preenchida nas outras situações.</param>
public record ResultadoRecebimento(SituacaoRecebimento Situacao, RespostaLoteVisao? Resposta, string? Mensagem);

/// <summary>
/// Recebe um lote de leituras do sistema de visão: confere cada uma, grava as boas e diz o
/// que aconteceu com cada uma. Uma leitura ruim não derruba as outras do lote.
/// </summary>
public class ReceptorLeiturasVisao
{
    private readonly ILeiturasVisaoService _leituras;
    private readonly TimeProvider _tempo;
    private readonly ILogger<ReceptorLeiturasVisao> _log;

    public ReceptorLeiturasVisao(ILeiturasVisaoService leituras, TimeProvider tempo, ILogger<ReceptorLeiturasVisao> log)
    {
        _leituras = leituras;
        _tempo = tempo;
        _log = log;
    }

    public async Task<ResultadoRecebimento> ReceberAsync(LoteLeiturasVisao? lote, CancellationToken cancellationToken = default)
    {
        if (lote?.Leituras is not { Count: > 0 } recebidas)
            return new ResultadoRecebimento(SituacaoRecebimento.CorpoInvalido, null,
                "O corpo precisa ter a lista \"leituras\" com pelo menos uma leitura.");

        if (recebidas.Count > ContratoVisao.MaximoLeiturasPorLote)
            return new ResultadoRecebimento(SituacaoRecebimento.LoteGrandeDemais, null,
                $"No máximo {ContratoVisao.MaximoLeiturasPorLote} leituras por chamada; vieram {recebidas.Count}. Divida o lote.");

        var agora = _tempo.GetUtcNow();
        var validas = new List<LeituraVisaoNova>(recebidas.Count);
        var recusadas = new List<LeituraVisaoRecusada>();
        foreach (var recebida in recebidas)
        {
            var (leitura, motivo) = ValidadorLeituraVisao.Validar(recebida, agora);
            if (leitura is not null)
                validas.Add(leitura);
            else
                recusadas.Add(new LeituraVisaoRecusada(recebida?.Id ?? "", motivo!));
        }

        var gravacao = await _leituras.GravarAsync(validas, cancellationToken);
        recusadas.AddRange(gravacao.Recusadas);

        // Fica no log (e na aba Logs do Desenvolvedor) para quem for cadastrar o equipamento
        // ou avisar o outro lado de um envio errado.
        if (recusadas.Count > 0)
        {
            _log.LogWarning(
                "Sistema de visão: {Quantidade} leitura(s) recusada(s) num lote de {Total}. Primeira: {Motivo} (id {Id}).",
                recusadas.Count, recebidas.Count, recusadas[0].Motivo, recusadas[0].Id);
        }

        return new ResultadoRecebimento(
            SituacaoRecebimento.Processado,
            new RespostaLoteVisao(gravacao.Aceitas, gravacao.Repetidas, recusadas),
            null);
    }
}
