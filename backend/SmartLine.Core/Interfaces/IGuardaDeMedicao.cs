namespace SmartLine.Core.Interfaces;

/// <summary>
/// Quem pode operar uma medição em andamento. Além de ser do usuário, a medição fica presa ao
/// <b>computador em que foi iniciada</b>: o mesmo login aberto em outra estação enxerga a
/// medição (no Overview e na lista de medições), mas não lança leitura, não registra parada e
/// não finaliza — senão duas pessoas apontam a mesma linha ao mesmo tempo.
///
/// O computador servidor é exceção e opera qualquer medição: é dele que o suporte e a
/// supervisão resolvem o que ficou aberto.
/// </summary>
public interface IGuardaDeMedicao
{
    /// <exception cref="MedicaoDeOutroComputadorException">O pedido veio de outro computador.</exception>
    Task GarantirPodeOperarAsync(Guid sessaoId, OrigemDoPedido origem, CancellationToken cancellationToken = default);

    /// <summary>Mesma regra, quando o que se tem em mãos é a parada e não a sessão.</summary>
    Task GarantirPodeOperarPelaParadaAsync(Guid paradaId, OrigemDoPedido origem, CancellationToken cancellationToken = default);
}

/// <summary>
/// De onde veio o pedido.
/// </summary>
/// <param name="Computador">
/// Nome do computador, informado pelo aplicativo instalado. Nulo quando a tela está aberta num
/// navegador comum (que não tem como saber em que máquina está).
/// </param>
/// <param name="DoProprioServidor">
/// O pedido nasceu no computador servidor — o aplicativo dele, ou um navegador aberto nele
/// mesmo. Esse pode tudo.
/// </param>
public readonly record struct OrigemDoPedido(string? Computador, bool DoProprioServidor)
{
    /// <summary>
    /// Daqui dá para operar uma medição iniciada em <paramref name="iniciadaNoComputador"/>?
    /// O servidor pode sempre; medição sem computador gravado (sessão antiga, ou iniciada por um
    /// navegador, que não se identifica) não tem com o que comparar e segue como sempre foi.
    /// </summary>
    public bool PodeOperar(string? iniciadaNoComputador) =>
        DoProprioServidor
        || string.IsNullOrWhiteSpace(iniciadaNoComputador)
        || string.Equals(iniciadaNoComputador, Computador, StringComparison.OrdinalIgnoreCase);
}

public class MedicaoDeOutroComputadorException : Exception
{
    public MedicaoDeOutroComputadorException(string computador)
        : base($"Esta medição foi iniciada no computador {computador}. Continue por lá, ou pelo computador servidor.") { }
}
