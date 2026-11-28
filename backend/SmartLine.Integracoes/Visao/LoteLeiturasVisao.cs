using System.Text.Json;
using SmartLine.Core.Interfaces;

namespace SmartLine.Integracoes.Visao;

/// <summary>Corpo de <c>POST /api/v1/integracoes/visao/leituras</c>: sempre uma lista.</summary>
public record LoteLeiturasVisao(IReadOnlyList<LeituraVisaoRecebida?>? Leituras);

/// <summary>
/// Uma leitura como chega, antes de qualquer conferência — por isso tudo é opcional e o
/// horário é texto: quem decide se vale é o <see cref="ValidadorLeituraVisao"/>.
/// </summary>
/// <param name="Contadores">Nome do tipo → valor acumulado. O valor fica cru para dar para recusar o que não é inteiro.</param>
public record LeituraVisaoRecebida(
    string? Id,
    string? Equipamento,
    string? Horario,
    Dictionary<string, JsonElement>? Contadores);

/// <summary>Resposta 200: o que aconteceu com cada leitura do lote.</summary>
/// <param name="Aceitas">Gravadas agora.</param>
/// <param name="Repetidas">Já tinham sido gravadas (mesmo <c>id</c>); nada mudou.</param>
/// <param name="Recusadas">Não foram gravadas, com o motivo de cada uma.</param>
public record RespostaLoteVisao(int Aceitas, int Repetidas, IReadOnlyList<LeituraVisaoRecusada> Recusadas);
