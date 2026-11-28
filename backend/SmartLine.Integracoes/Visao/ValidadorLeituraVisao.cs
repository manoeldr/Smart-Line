using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using SmartLine.Core.Interfaces;

namespace SmartLine.Integracoes.Visao;

/// <summary>
/// Confere o formato de uma leitura recebida do sistema de visão. O que depende do banco
/// (equipamento cadastrado, leitura repetida) fica com <see cref="ILeiturasVisaoService"/>.
/// </summary>
public static partial class ValidadorLeituraVisao
{
    // Data e hora ISO 8601 com o fuso escrito: "2026-11-27T15:04:05.250Z" ou "...-03:00".
    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(:\d{2}(\.\d+)?)?(Z|[+-]\d{2}:\d{2})$")]
    private static partial Regex HorarioComFuso();

    // O mesmo, sem o fuso: é o erro mais provável, e merece um motivo que diga isso.
    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(:\d{2}(\.\d+)?)?$")]
    private static partial Regex HorarioSemFuso();

    /// <summary>
    /// A leitura pronta para gravar, ou o motivo da recusa (texto que vai na resposta, para o
    /// log do sistema de visão).
    /// </summary>
    /// <param name="agora">Relógio do SmartLine, para recusar horário no futuro.</param>
    public static (LeituraVisaoNova? Leitura, string? Motivo) Validar(LeituraVisaoRecebida? recebida, DateTimeOffset agora)
    {
        if (recebida is null)
            return (null, "Leitura vazia");

        if (!Guid.TryParse(recebida.Id, out var id) || id == Guid.Empty)
            return (null, "id não é um UUID");

        if (string.IsNullOrWhiteSpace(recebida.Equipamento))
            return (null, "equipamento não informado");
        var equipamento = LimitesEquipamentoVisao.NormalizarCodigo(recebida.Equipamento);
        if (equipamento is null)
            return (null, $"equipamento inválido: \"{recebida.Equipamento.Trim()}\"");

        if (string.IsNullOrWhiteSpace(recebida.Horario))
            return (null, "horario não informado");
        var texto = recebida.Horario.Trim();
        if (HorarioSemFuso().IsMatch(texto))
            return (null, "horario sem fuso (use Z ou -03:00 no final)");
        if (!HorarioComFuso().IsMatch(texto)
            || !DateTimeOffset.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.None, out var horario))
            return (null, $"horario inválido: \"{texto}\"");
        if (horario > agora + ContratoVisao.ToleranciaFuturo)
            return (null, "horario mais de 5 minutos no futuro");

        if (recebida.Contadores is not { Count: > 0 } recebidos)
            return (null, "contadores não informados");
        if (recebidos.Count > ContratoVisao.MaximoContadores)
            return (null, $"contadores demais (máximo {ContratoVisao.MaximoContadores})");

        var contadores = new Dictionary<string, long>(recebidos.Count);
        foreach (var (nome, valor) in recebidos)
        {
            if (string.IsNullOrWhiteSpace(nome) || nome.Length > ContratoVisao.TamanhoMaximoNomeContador)
                return (null, "nome de contador vazio ou longo demais");
            if (valor.ValueKind != JsonValueKind.Number || !valor.TryGetInt64(out var numero) || numero < 0)
                return (null, $"contador {nome} negativo ou não inteiro");
            contadores[nome] = numero;
        }

        foreach (var obrigatorio in ContratoVisao.ContadoresObrigatorios)
        {
            if (!contadores.ContainsKey(obrigatorio))
                return (null, $"falta o contador {obrigatorio}");
        }

        return (new LeituraVisaoNova(id, equipamento, horario.UtcDateTime, JsonSerializer.Serialize(contadores)), null);
    }
}
