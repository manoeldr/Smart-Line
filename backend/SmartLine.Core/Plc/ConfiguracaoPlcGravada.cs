using System.Text.Json;
using System.Text.Json.Serialization;

namespace SmartLine.Core.Plc;

/// <summary>Onde está o PLC de uma medição. O DB é o "endereço geral" informado ao iniciar.</summary>
/// <param name="Cpu">Família da CPU: S71500 (padrão), S71200, S7300, S7400.</param>
/// <param name="Simulado">Verdadeiro quando a medição usa o simulador de PLC em vez de um PLC na rede.</param>
public sealed record ConexaoPlc(
    string Ip,
    int NumeroDb,
    int Rack = 0,
    int Slot = 1,
    string Cpu = "S71500",
    int Porta = 102,
    bool Simulado = false);

/// <summary>Um status da tabela, com o motivo de parada da máquina que ele recebeu ao iniciar.</summary>
public sealed record StatusPlcGravado(long Valor, string Texto, ContaComoPlc ContaComo, Guid? MotivoParadaId);

/// <summary>
/// O que uma medição automática guarda em <c>Acompanhamento.ConfiguracaoPlc</c> (JSON): a
/// conexão, o multiplicador e uma <b>cópia</b> da tabela de PLC escolhida. Com a cópia, editar
/// ou excluir a tabela em Configurações não muda uma coleta em andamento, e o histórico sabe
/// com que tabela cada medição foi feita.
/// </summary>
public sealed record ConfiguracaoPlcGravada(
    ConexaoPlc Conexao,
    int Multiplicador,
    string NomeTabela,
    LeituraStatusPlc LeituraStatus,
    IReadOnlyList<PontoPlc> Pontos,
    IReadOnlyList<StatusPlcGravado> Status)
{
    // Enums por nome: o JSON continua legível e não quebra se um valor novo entrar no meio do enum.
    private static readonly JsonSerializerOptions Opcoes = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Monta a cópia a partir da tabela escolhida e dos motivos criados na máquina.</summary>
    /// <exception cref="ArgumentException">A tabela ainda tem status sem "conta como".</exception>
    public static ConfiguracaoPlcGravada De(
        TabelaPlc tabela,
        ConexaoPlc conexao,
        int multiplicador,
        IReadOnlyDictionary<long, Guid> motivosPorStatus)
    {
        var semClassificacao = tabela.StatusSemClassificacao;
        if (semClassificacao.Count > 0)
        {
            var textos = string.Join(", ", semClassificacao.Select(s => s.Texto));
            throw new ArgumentException(
                $"A tabela \"{tabela.Nome}\" tem status sem \"conta como\": {textos}. Defina antes de iniciar a medição.",
                nameof(tabela));
        }

        return new ConfiguracaoPlcGravada(
            conexao,
            multiplicador,
            tabela.Nome,
            tabela.LeituraStatus,
            tabela.Pontos,
            tabela.Status
                .Select(s => new StatusPlcGravado(
                    s.Valor,
                    s.Texto,
                    s.ContaComo!.Value,
                    motivosPorStatus.TryGetValue(s.Valor, out var motivo) ? motivo : null))
                .ToList());
    }

    public string ParaJson() => JsonSerializer.Serialize(this, Opcoes);

    /// <exception cref="InvalidOperationException">JSON vazio ou que não é uma configuração de PLC.</exception>
    public static ConfiguracaoPlcGravada DeJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new InvalidOperationException("A medição não tem a configuração do PLC guardada.");

        try
        {
            return JsonSerializer.Deserialize<ConfiguracaoPlcGravada>(json, Opcoes)
                   ?? throw new InvalidOperationException("A configuração do PLC guardada está vazia.");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("A configuração do PLC guardada não pôde ser lida.", ex);
        }
    }

    /// <summary>A tabela copiada, no modelo puro.</summary>
    public TabelaPlc Tabela() => new(
        NomeTabela,
        LeituraStatus,
        Pontos,
        Status.Select(s => new StatusPlc(s.Valor, s.Texto, s.ContaComo)));

    /// <summary>O que o <see cref="EstadoMaquinaPlc"/> precisa para interpretar as leituras.</summary>
    public ConfiguracaoColetaPlc ParaColeta(TimeSpan tempoDeteccaoParada, TimeSpan tempoSemComunicacao) => new(
        Tabela(),
        Multiplicador,
        tempoDeteccaoParada,
        tempoSemComunicacao,
        Status.Where(s => s.MotivoParadaId is not null).ToDictionary(s => s.Valor, s => s.MotivoParadaId!.Value));
}
