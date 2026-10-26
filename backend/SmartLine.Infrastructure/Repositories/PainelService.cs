using SmartLine.Core.Interfaces;

namespace SmartLine.Infrastructure.Repositories;

/// <inheritdoc cref="IPainelService"/>
public class PainelService : IPainelService
{
    private readonly IClienteService _clienteService;
    private readonly IDashboardService _dashboardService;

    public PainelService(IClienteService clienteService, IDashboardService dashboardService)
    {
        _clienteService = clienteService;
        _dashboardService = dashboardService;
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

                linhasDoPainel.Add(new PainelLinhaDto(linha, geral));
            }

            if (linhasDoPainel.Count > 0)
                painel.Add(new PainelClienteDto(cliente.Id, cliente.Nome, linhasDoPainel));
        }

        return painel;
    }
}
