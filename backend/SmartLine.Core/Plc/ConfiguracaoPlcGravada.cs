using System.Text.Json;
using System.Text.Json.Serialization;

namespace SmartLine.Core.Plc;

/// <summary>Onde está o PLC de uma medição. O DB vem da tabela de PLC, ajustável ao iniciar.</summary>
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

/// <summary>
/// Uma linha da tabela como ficou na medição. As de parada levam o motivo de parada da máquina
/// que receberam ao iniciar; as "só mostrar", o campo de coleta da máquina onde o valor é gravado.
/// </summary>
public sealed record LinhaPlcGravada(
    string Texto,
    bool Obrigatorio,
    TipoDadoPlc Tipo,
    int Byte,
    int? Bit,
    UsoPlc Uso,
    Guid? MotivoParadaId,
    long? Valor = null,
    Guid? CampoMaquinaId = null);

/// <summary>
/// O que uma medição automática guarda em <c>Acompanhamento.ConfiguracaoPlc</c> (JSON): a
/// conexão, o multiplicador e uma <b>cópia</b> da tabela de PLC escolhida, só com as linhas que
/// a medição coleta. Com a cópia, editar ou excluir a tabela em Configurações não muda uma
/// coleta em andamento, e o histórico sabe com que tabela cada medição foi feita.
/// </summary>
public sealed record ConfiguracaoPlcGravada(
    ConexaoPlc Conexao,
    int Multiplicador,
    string NomeTabela,
    IReadOnlyList<LinhaPlcGravada> Linhas)
{
    // Enums por nome: o JSON continua legível e não quebra se um valor novo entrar no meio do enum.
    private static readonly JsonSerializerOptions Opcoes = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Monta a cópia a partir da tabela da medição e dos motivos criados na máquina.</summary>
    /// <param name="tabela">Já sem as linhas que a medição não coleta (ver <see cref="TabelaPlc.ParaMedicao"/>).</param>
    /// <param name="motivosPorLinha">Motivo de parada pelo texto da linha.</param>
    /// <param name="camposPorLinha">Campo de coleta da máquina pelo texto da linha "só mostrar".</param>
    /// <exception cref="ArgumentException">A tabela ainda tem linha sem "usar como".</exception>
    public static ConfiguracaoPlcGravada De(
        TabelaPlc tabela,
        ConexaoPlc conexao,
        int multiplicador,
        IReadOnlyDictionary<string, Guid> motivosPorLinha,
        IReadOnlyDictionary<string, Guid>? camposPorLinha = null)
    {
        var semUso = tabela.LinhasSemUso;
        if (semUso.Count > 0)
        {
            var textos = string.Join(", ", semUso.Select(l => l.Texto));
            throw new ArgumentException(
                $"A tabela \"{tabela.Nome}\" tem linhas sem \"usar como\": {textos}. Defina antes de iniciar a medição.",
                nameof(tabela));
        }

        return new ConfiguracaoPlcGravada(
            conexao,
            multiplicador,
            tabela.Nome,
            tabela.Linhas
                .Select(l => new LinhaPlcGravada(
                    l.Texto,
                    l.Obrigatorio,
                    l.Tipo,
                    l.Byte,
                    l.Bit,
                    l.Uso!.Value,
                    motivosPorLinha.TryGetValue(l.Texto, out var motivo) ? motivo : null,
                    l.Valor,
                    camposPorLinha is not null && camposPorLinha.TryGetValue(l.Texto, out var campo) ? campo : null))
                .ToList());
    }

    public string ParaJson() => JsonSerializer.Serialize(this, Opcoes);

    /// <exception cref="InvalidOperationException">
    /// JSON vazio, que não é uma configuração de PLC, ou do formato anterior à tabela de linhas
    /// livres (medições de teste de 02/12/2026).
    /// </exception>
    public static ConfiguracaoPlcGravada DeJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new InvalidOperationException("A medição não tem a configuração do PLC guardada.");

        ConfiguracaoPlcGravada? gravada;
        try
        {
            gravada = JsonSerializer.Deserialize<ConfiguracaoPlcGravada>(json, Opcoes);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("A configuração do PLC guardada não pôde ser lida.", ex);
        }

        if (gravada?.Conexao is null || gravada.Linhas is null)
            throw new InvalidOperationException("A configuração do PLC guardada está vazia ou é de um formato antigo.");

        return gravada;
    }

    /// <summary>A tabela copiada, no modelo puro.</summary>
    public TabelaPlc Tabela() => new(
        NomeTabela,
        Conexao.NumeroDb,
        Linhas.Select(l => new LinhaPlc(l.Texto, l.Obrigatorio, l.Tipo, l.Byte, l.Bit, l.Uso, l.Valor)));

    /// <summary>O que o <see cref="EstadoMaquinaPlc"/> precisa para interpretar as leituras.</summary>
    public ConfiguracaoColetaPlc ParaColeta(TimeSpan tempoDeteccaoParada, TimeSpan tempoSemComunicacao) => new(
        Tabela(),
        Multiplicador,
        tempoDeteccaoParada,
        tempoSemComunicacao,
        Linhas.Where(l => l.MotivoParadaId is not null).ToDictionary(l => l.Texto, l => l.MotivoParadaId!.Value),
        Linhas.Where(l => l.CampoMaquinaId is not null).ToDictionary(l => l.Texto, l => l.CampoMaquinaId!.Value));
}
