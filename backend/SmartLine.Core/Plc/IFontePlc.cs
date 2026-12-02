namespace SmartLine.Core.Plc;

/// <summary>
/// De onde vêm as leituras de UMA máquina no Modo Automático: um PLC por S7 ou o simulador.
/// O coletor só conhece esta interface e a <see cref="AmostraPlc"/>.
///
/// Substitui o <c>IPlcDataSource</c> de setembro, que devolvia o bloco fixo de 88 bytes: aqui
/// a leitura já vem no formato da tabela de PLC da medição (ADR 0012).
/// </summary>
/// <remarks>
/// Contrato de toda implementação:
/// <para><b>Conexão preguiçosa.</b> Nada de conectar no construtor: a primeira leitura abre a
/// conexão. PLC desligado não pode travar a subida do backend.</para>
/// <para><b>Reutilizável.</b> Depois de uma falha a instância continua valendo: a próxima
/// leitura tenta de novo. Quem decide o ritmo das tentativas é o coletor.</para>
/// <para><b>Não é thread-safe.</b> O coletor faz uma leitura por vez em cada máquina.</para>
/// <para><b>Leitura coerente.</b> Todos os dados da amostra vêm da mesma ida ao PLC, com o
/// instante em UTC.</para>
/// </remarks>
public interface IFontePlc : IAsyncDisposable
{
    /// <summary>Lê os dados da tabela agora.</summary>
    /// <exception cref="PlcIndisponivelException">
    /// O PLC não respondeu (desligado, rede, DB inexistente, tempo esgotado). É falha de
    /// operação, não de programa: o coletor trata como falta de comunicação.
    /// </exception>
    /// <exception cref="OperationCanceledException">A leitura foi cancelada por quem chamou.</exception>
    Task<AmostraPlc> LerAsync(CancellationToken cancellationToken = default);
}
