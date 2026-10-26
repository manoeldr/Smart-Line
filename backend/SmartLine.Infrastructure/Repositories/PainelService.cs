using SmartLine.Core.Interfaces;

namespace SmartLine.Infrastructure.Repositories;

/// <inheritdoc cref="IPainelService"/>
public class PainelService : IPainelService
{
    private readonly IClienteService _clienteService;
    private readonly IDashboardService _dashboardService;
    private readonly ISessaoDetalheService _sessaoDetalheService;

    public PainelService(
        IClienteService clienteService,
        IDashboardService dashboardService,
        ISessaoDetalheService sessaoDetalheService)
    {
        _clienteService = clienteService;
        _dashboardService = dashboardService;
        _sessaoDetalheService = sessaoDetalheService;
    }

    public async Task<IList<PainelClienteDto>> ObterAsync(DateTime inicio, DateTime fim)
    {
        var painel = new List<PainelClienteDto>();

        foreach (var cliente in (await _clienteService.GetAllAsync()).Where(c => c.Ativo))
        {
            // Situação de agora de cada máquina: o mesmo que o Overview mostra sem filtro de data.
            var linhas = await _clienteService.GetLinhasAsync(Guid.Parse(cliente.Id));
            var linhasDoPainel = new List<PainelLinhaDto>();

            // Só as linhas com alguma máquina medindo agora: é um painel de medição, não de
            // cadastro. Também evita consultar o Dashboard de linha parada.
            foreach (var linha in linhas.Where(l => l.Ativo && l.Maquinas.Any(m => m.SessaoAtiva)))
            {
                // Indicadores da linha, iguais aos da visão Linha do Dashboard.
                var geral = await _dashboardService.GetLinhaGeralAsync(Guid.Parse(linha.Id), inicio, fim);

                // Linha do tempo: o detalhe da sessão em andamento de cada máquina, na ordem da
                // linha — a mesma fonte que o Overview usa.
                var sessoes = new List<SessaoDetalheDto>();
                foreach (var maquina in linha.Maquinas.Where(m => m.Ativo && m.SessaoAtivaId is not null))
                {
                    if (!Guid.TryParse(maquina.SessaoAtivaId, out var sessaoId)) continue;
                    if (await _sessaoDetalheService.GetSessaoDetalheAsync(sessaoId) is { } detalhe)
                        sessoes.Add(detalhe);
                }

                linhasDoPainel.Add(new PainelLinhaDto(linha, geral, sessoes));
            }

            if (linhasDoPainel.Count > 0)
                painel.Add(new PainelClienteDto(cliente.Id, cliente.Nome, linhasDoPainel));
        }

        return painel;
    }
}
