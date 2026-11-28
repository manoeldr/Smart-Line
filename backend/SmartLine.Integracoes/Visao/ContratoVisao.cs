namespace SmartLine.Integracoes.Visao;

/// <summary>
/// Os números do contrato com o sistema de visão (documento "SLS — Contrato de integração:
/// sistema de visão"). Mudar algum aqui é mudar o contrato: avisar o outro lado.
/// </summary>
public static class ContratoVisao
{
    /// <summary>Leituras por chamada. Acima disso a chamada inteira é recusada (413).</summary>
    public const int MaximoLeiturasPorLote = 500;

    /// <summary>Folga para relógio adiantado do sistema de visão; além disso a leitura é recusada.</summary>
    public static readonly TimeSpan ToleranciaFuturo = TimeSpan.FromMinutes(5);

    /// <summary>Contadores que toda leitura traz. Outros tipos de garrafa entram como chaves a mais.</summary>
    public static readonly IReadOnlyList<string> ContadoresObrigatorios = ["em_pe", "tombadas"];

    /// <summary>Limites de bom senso para o objeto <c>contadores</c>.</summary>
    public const int MaximoContadores = 32;
    public const int TamanhoMaximoNomeContador = 40;
}
