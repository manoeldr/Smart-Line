using SmartLine.Core.Plc;

namespace SmartLine.Core.Interfaces;

/// <summary>
/// Cadastro das tabelas de PLC (Configurações → Tabelas de PLC, ADR 0012). Quantas o usuário
/// quiser, criadas do zero ou copiando uma existente. A medição em andamento guarda a própria
/// cópia, então editar ou excluir uma tabela nunca afeta uma coleta que já começou.
/// </summary>
public interface ITabelasPlcService
{
    /// <summary>Todas as tabelas, por nome.</summary>
    Task<IReadOnlyList<TabelaPlcDto>> ListarAsync(CancellationToken cancellationToken = default);

    /// <summary>Uma tabela, ou nulo se não existe.</summary>
    Task<TabelaPlcDto?> ObterAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Grava uma tabela (sem Id, cria; com Id, substitui o conteúdo).</summary>
    /// <returns>A tabela gravada, ou nulo se o Id informado não existe.</returns>
    /// <exception cref="TabelaPlcInvalidaException">Tabela inválida ou nome já usado; a mensagem diz o que corrigir.</exception>
    Task<TabelaPlcDto?> SalvarAsync(SalvarTabelaPlcRequest req, CancellationToken cancellationToken = default);

    /// <summary>Cria uma tabela igual, com o nome "… (cópia)".</summary>
    /// <returns>A tabela nova, ou nulo se a de origem não existe.</returns>
    Task<TabelaPlcDto?> CopiarAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Exclui a tabela e as linhas dela.</summary>
    /// <returns>Falso se não existia.</returns>
    Task<bool> ExcluirAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Cria a tabela "Sanmartin – Weihenstephan" quando não há <b>nenhuma</b> tabela (instalação
    /// nova ou banco anterior a esta versão). Havendo qualquer uma, não faz nada: a padrão pode
    /// ser editada ou excluída e não volta sozinha.
    /// </summary>
    /// <returns>Verdadeiro se criou.</returns>
    Task<bool> GarantirPadraoAsync(CancellationToken cancellationToken = default);
}

/// <param name="Endereco">Byte dentro do DB.</param>
/// <param name="Bit">Só para Bool: de 0 a 7.</param>
public record DadoTabelaPlcDto(DadoPlc Dado, TipoDadoPlc Tipo, int Endereco, int? Bit);

/// <param name="ContaComo">Nulo = ainda não definido.</param>
public record StatusTabelaPlcDto(long Valor, string Texto, ContaComoPlc? ContaComo);

/// <param name="Status">Na ordem da tabela (a que o usuário arrastou).</param>
/// <param name="ProntaParaMedir">Falso enquanto houver status sem "conta como".</param>
public record TabelaPlcDto(
    Guid Id,
    string Nome,
    LeituraStatusPlc LeituraStatus,
    IReadOnlyList<DadoTabelaPlcDto> Dados,
    IReadOnlyList<StatusTabelaPlcDto> Status,
    bool ProntaParaMedir
);

/// <param name="Status">Na ordem em que devem ficar.</param>
public record SalvarTabelaPlcRequest(
    Guid? Id,
    string Nome,
    LeituraStatusPlc LeituraStatus,
    IReadOnlyList<DadoTabelaPlcDto> Dados,
    IReadOnlyList<StatusTabelaPlcDto> Status
);

public static class LimitesTabelaPlc
{
    public const int TamanhoMaximoNome = 100;
}

public class TabelaPlcInvalidaException : Exception
{
    public TabelaPlcInvalidaException(string mensagem) : base(mensagem) { }
}
