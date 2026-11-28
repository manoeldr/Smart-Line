namespace SmartLine.Core.Interfaces;

/// <summary>
/// Cadastro dos equipamentos (câmeras) dos sistemas de visão: o código que identifica cada
/// um nas leituras e a máquina da linha a que ele pertence.
/// </summary>
public interface IEquipamentosVisaoService
{
    /// <summary>Todos os cadastrados, pelo código.</summary>
    Task<IReadOnlyList<EquipamentoVisaoDto>> ListarAsync(CancellationToken cancellationToken = default);

    /// <summary>Cadastra. Recusa código inválido ou repetido, máquina inexistente, endereço que não é http(s).</summary>
    Task<ResultadoCadastro<EquipamentoVisaoDto>> AdicionarAsync(SalvarEquipamentoVisaoRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Altera. A chave do sistema de visão só muda se vier preenchida: nula = fica a que
    /// está; vazia = remove.
    /// </summary>
    Task<ResultadoCadastro<EquipamentoVisaoDto>> EditarAsync(Guid id, SalvarEquipamentoVisaoRequest request, CancellationToken cancellationToken = default);

    /// <summary>Tira do cadastro, junto com as leituras recebidas dele.</summary>
    Task<ResultadoCadastro<bool>> RemoverAsync(Guid id, CancellationToken cancellationToken = default);
}

/// <param name="Codigo">Como digitado (ex.: "visao-01"); é gravado em maiúsculas.</param>
/// <param name="MaquinaLinhaId">Opcional: a máquina da linha que a câmera observa.</param>
/// <param name="EnderecoSistema">Opcional: endereço http(s) do sistema de visão.</param>
/// <param name="ChaveSistema">Opcional: chave fornecida pelo sistema de visão.</param>
public record SalvarEquipamentoVisaoRequest(
    string? Codigo,
    string? Nome,
    Guid? MaquinaLinhaId,
    string? EnderecoSistema,
    string? ChaveSistema);

/// <param name="TemChaveSistema">A chave em si nunca é devolvida.</param>
/// <param name="UltimaLeituraEm">Horário (do sistema de visão) da leitura mais recente; nulo se nunca enviou.</param>
public record EquipamentoVisaoDto(
    Guid Id,
    string Codigo,
    string? Nome,
    Guid? MaquinaLinhaId,
    string? Maquina,
    string? Linha,
    string? Cliente,
    string? EnderecoSistema,
    bool TemChaveSistema,
    DateTime CriadoEm,
    DateTime? UltimaLeituraEm);

/// <summary>Limites do cadastro de equipamentos de visão e a forma canônica do código.</summary>
public static class LimitesEquipamentoVisao
{
    public const int TamanhoMaximoCodigo = 40;
    public const int TamanhoMaximoNome = 60;
    public const int TamanhoMaximoEndereco = 200;
    public const int TamanhoMaximoChave = 200;

    /// <summary>
    /// Código na forma em que é gravado e comparado: sem espaços nas pontas e em maiúsculas.
    /// Aceita letras sem acento, números, hífen e sublinhado. Nulo se vazio ou inválido.
    /// </summary>
    public static string? NormalizarCodigo(string? codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            return null;

        var limpo = codigo.Trim().ToUpperInvariant();
        if (limpo.Length > TamanhoMaximoCodigo)
            return null;

        foreach (var c in limpo)
        {
            if (!(c is >= 'A' and <= 'Z' or >= '0' and <= '9' or '-' or '_'))
                return null;
        }

        return limpo;
    }
}
