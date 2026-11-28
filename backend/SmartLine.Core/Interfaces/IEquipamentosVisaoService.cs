namespace SmartLine.Core.Interfaces;

/// <summary>
/// Cadastro dos equipamentos (câmeras) dos sistemas de visão: o código que identifica cada
/// um nas leituras e o ponto da linha em que ele está (a câmera fica num trecho de transporte).
/// </summary>
public interface IEquipamentosVisaoService
{
    /// <summary>Todos os cadastrados, pelo código.</summary>
    Task<IReadOnlyList<EquipamentoVisaoDto>> ListarAsync(CancellationToken cancellationToken = default);

    /// <summary>Cadastra. Recusa código inválido ou repetido, linha ou máquina inexistente, máquina de outra linha, endereço que não é http(s).</summary>
    Task<ResultadoCadastro<EquipamentoVisaoDto>> AdicionarAsync(SalvarEquipamentoVisaoRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Altera. A chave do sistema de visão só muda se vier preenchida: nula = fica a que
    /// está; vazia = remove.
    /// </summary>
    Task<ResultadoCadastro<EquipamentoVisaoDto>> EditarAsync(Guid id, SalvarEquipamentoVisaoRequest request, CancellationToken cancellationToken = default);

    /// <summary>Tira do cadastro, junto com as leituras recebidas dele.</summary>
    Task<ResultadoCadastro<bool>> RemoverAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// O que é preciso para chamar o sistema de visão por este equipamento (zerar, imagem).
    /// Nulo se o equipamento não existe. **Traz a chave**: é para uso interno do backend, nunca
    /// para devolver numa resposta.
    /// </summary>
    Task<AcessoSistemaVisao?> ObterAcessoAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Grava quem zerou e quando (chamar só depois de o sistema de visão confirmar). Devolve o instante gravado.</summary>
    Task<DateTime> RegistrarZeramentoAsync(Guid id, Guid usuarioId, CancellationToken cancellationToken = default);
}

/// <param name="EnderecoSistema">Nulo = o equipamento só recebe leituras; não há como zerar nem ver a imagem.</param>
public record AcessoSistemaVisao(Guid Id, string Codigo, string? EnderecoSistema, string? ChaveSistema);

/// <param name="Codigo">Como digitado (ex.: "visao-01"); é gravado em maiúsculas.</param>
/// <param name="LinhaId">Opcional: a linha em que a câmera está. Se vier só a máquina, é a linha dela.</param>
/// <param name="DepoisDaMaquinaLinhaId">Opcional: a câmera fica no transporte que sai desta máquina. Nulo = início da linha.</param>
/// <param name="EnderecoSistema">Opcional: endereço http(s) do sistema de visão.</param>
/// <param name="ChaveSistema">Opcional: chave fornecida pelo sistema de visão.</param>
public record SalvarEquipamentoVisaoRequest(
    string? Codigo,
    string? Nome,
    Guid? LinhaId,
    Guid? DepoisDaMaquinaLinhaId,
    string? EnderecoSistema,
    string? ChaveSistema);

/// <param name="TemChaveSistema">A chave em si nunca é devolvida.</param>
/// <param name="UltimaLeituraEm">Horário (do sistema de visão) da leitura mais recente; nulo se nunca enviou.</param>
public record EquipamentoVisaoDto(
    Guid Id,
    string Codigo,
    string? Nome,
    Guid? LinhaId,
    string? Linha,
    string? Cliente,
    Guid? DepoisDaMaquinaLinhaId,
    string? DepoisDaMaquina,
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
    /// O sistema de visão manda uma leitura a cada 5 segundos, mesmo sem mudança: mais do que
    /// isto sem receber nada = equipamento sem comunicação.
    /// </summary>
    public static readonly TimeSpan SemComunicacaoApos = TimeSpan.FromSeconds(90);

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
