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
            // Situação de agora de cada máquina (o mesmo que o Overview mostra sem filtro de data).
            var linhas = await _clienteService.GetLinhasAsync(Guid.Parse(cliente.Id));
            var linhasDoPainel = new List<PainelLinhaDto>();

            // Só as linhas com alguma máquina medindo agora: é um painel de medição, não de
            // cadastro. Também evita consultar o Dashboard de linha parada.
            foreach (var linha in linhas.Where(l => l.Ativo && l.Maquinas.Any(m => m.SessaoAtiva)))
            {
                // Indicadores do dia, iguais aos da visão Linha do Dashboard.
                var geral = await _dashboardService.GetLinhaGeralAsync(Guid.Parse(linha.Id), inicio, fim);
                var resumoPorMaquina = geral.Maquinas.ToDictionary(m => m.MaquinaLinhaId);

                // Todas as máquinas da linha, inclusive as sem medição: dão o contexto da linha.
                var maquinas = linha.Maquinas.Select(m =>
                {
                    var resumo = resumoPorMaquina.GetValueOrDefault(m.Id);
                    return new PainelMaquinaDto(
                        Id: m.Id,
                        Nome: m.MaquinaNome,
                        Critica: m.Critica,
                        EmMedicao: m.SessaoAtiva,
                        Situacao: m.Status,
                        MotivoParada: m.MotivoParadaAtual,
                        // O OEE da máquina vem do resumo da linha (mesma sessão, mesmo cálculo);
                        // sem sessão no dia, fica indisponível em vez de 0 %.
                        Oee: resumo?.TemSessao == true ? resumo.Oee : null,
                        Producao: resumo?.Producao ?? 0,
                        Refugo: resumo?.Refugo ?? 0,
                        TempoParadoMs: resumo?.TempoParadoMs ?? 0,
                        NumParadas: resumo?.NumParadas ?? 0,
                        AcompanhamentoId: m.AcompanhamentoId);
                }).ToList();

                linhasDoPainel.Add(new PainelLinhaDto(
                    Id: linha.Id,
                    Nome: linha.Nome,
                    Oee: geral.Oee,
                    Disponibilidade: geral.Disponibilidade,
                    Performance: geral.Performance,
                    Qualidade: geral.Qualidade,
                    Producao: geral.Producao,
                    Refugo: geral.RefugoTotal,
                    TempoParadoMs: geral.TempoParadoTotalMs,
                    NumParadas: geral.NumParadas,
                    MaquinaReferencia: geral.MaquinaReferencia,
                    Maquinas: maquinas));
            }

            if (linhasDoPainel.Count > 0)
                painel.Add(new PainelClienteDto(cliente.Id, cliente.Nome, linhasDoPainel));
        }

        return painel;
    }
}
