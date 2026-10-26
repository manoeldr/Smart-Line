using System.Net;
using Microsoft.AspNetCore.Mvc;
using SmartLine.Core.Interfaces;

namespace SmartLine.API.Origem;

/// <summary>
/// De qual computador veio o pedido — usado para prender a medição ao computador que a iniciou
/// (ver <see cref="IGuardaDeMedicao"/>).
/// </summary>
public static class OrigemDoPedidoExtensions
{
    /// <summary>Cabeçalho que o aplicativo instalado manda em toda chamada (ver services/api.ts).</summary>
    public const string Cabecalho = "X-SmartLine-Computador";

    public static OrigemDoPedido Origem(this ControllerBase controller)
    {
        var computador = controller.Request.Headers[Cabecalho].ToString();
        if (string.IsNullOrWhiteSpace(computador)) computador = null;

        return new OrigemDoPedido(computador?.Trim(), DoProprioServidor(controller, computador));
    }

    /// <summary>
    /// O pedido nasceu no próprio computador servidor? Vale tanto pelo nome que o aplicativo
    /// manda quanto pela conexão ser local (navegador aberto no servidor, ou o ambiente de
    /// desenvolvimento, onde não há aplicativo para mandar o cabeçalho).
    /// </summary>
    private static bool DoProprioServidor(ControllerBase controller, string? computador)
    {
        if (string.Equals(computador, Environment.MachineName, StringComparison.OrdinalIgnoreCase))
            return true;

        var endereco = controller.HttpContext.Connection.RemoteIpAddress;
        if (endereco is null) return true;   // sem conexão identificável (testes): não trava nada
        if (IPAddress.IsLoopback(endereco)) return true;

        // O servidor chamando a si mesmo por um IP da própria placa também é local.
        return controller.HttpContext.Connection.LocalIpAddress is { } local && local.Equals(endereco);
    }
}
