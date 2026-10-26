namespace SmartLine.Core.Interfaces;

/// <summary>
/// Painel de fábrica: a tela que abre no navegador da rede sem login (uma TV no corredor, o PC
/// da qualidade), mostrando as linhas <b>em medição</b> deste computador.
///
/// É uma cópia do Overview, e por isso devolve exatamente o que os blocos dele consomem — as
/// linhas com a situação ao vivo das máquinas, a visão geral da linha e o detalhe da sessão de
/// cada máquina (para a linha do tempo). Assim a tela pública reaproveita os mesmos componentes,
/// sem cálculo nem desenho duplicado.
///
/// Linha sem nenhuma máquina medindo fica fora: é painel de medição, não de cadastro. Com nada
/// em andamento a lista volta vazia e a tela diz isso. Só leitura e só o dia de hoje.
/// </summary>
public interface IPainelService
{
    /// <param name="inicio">Começo do dia de hoje (em UTC, como o Dashboard recebe o período).</param>
    /// <param name="fim">Fim do mesmo dia, também em UTC.</param>
    Task<IList<PainelClienteDto>> ObterAsync(DateTime inicio, DateTime fim);
}

/// <summary>Um cliente com pelo menos uma linha em medição (os outros ficam fora do painel).</summary>
public record PainelClienteDto(
    string Id,
    string Nome,
    IList<PainelLinhaDto> Linhas
);

/// <param name="Linha">O mesmo que o Overview recebe em <c>GET clientes/{id}/linhas</c>.</param>
/// <param name="Geral">O mesmo da visão Linha do Dashboard: indicadores da crítica e paradas somadas.</param>
/// <param name="Sessoes">Detalhe da sessão de cada máquina que está medindo, para a linha do tempo.</param>
public record PainelLinhaDto(
    LinhaOverviewDto Linha,
    LinhaDashboardDto Geral,
    IList<SessaoDetalheDto> Sessoes
);
