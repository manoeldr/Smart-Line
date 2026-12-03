using Microsoft.EntityFrameworkCore;
using SmartLine.Core.Enums;
using SmartLine.Core.Interfaces;
using SmartLine.Infrastructure.Data;

namespace SmartLine.Infrastructure.Repositories;

public class ClienteService : IClienteService
{
    private readonly SmartLineDbContext _context;
    private readonly IOeeService _oeeService;

    public ClienteService(SmartLineDbContext context, IOeeService oeeService)
    {
        _context = context;
        _oeeService = oeeService;
    }

    public async Task<IList<ClienteDto>> GetAllAsync()
    {
        return await _context.Clientes
            .Where(c => c.Ativo)
            .OrderBy(c => c.Nome)
            .Select(c => new ClienteDto(
                c.Id.ToString(),
                c.Nome,
                c.Estado,
                c.Ativo
            ))
            .ToListAsync();
    }

    public async Task<ClienteDto?> GetByIdAsync(Guid id)
    {
        var c = await _context.Clientes.FindAsync(id);
        if (c is null) return null;
        return new ClienteDto(c.Id.ToString(), c.Nome, c.Estado, c.Ativo);
    }

    public async Task<IList<string>> GetDatasComSessaoAsync(Guid clienteId, Guid? linhaId = null)
    {
        var sessoes = await _context.Sessoes
            .AsNoTracking()
            .Where(s => s.MaquinaLinha.Linha.ClienteId == clienteId)
            .Where(s => linhaId == null || s.MaquinaLinha.LinhaId == linhaId)
            .Select(s => new { s.Inicio, s.Fim })
            .ToListAsync();

        var agora = DateTime.UtcNow;
        var dias = new SortedSet<DateTime>();
        foreach (var s in sessoes)
        {
            var de = DiaLocal(s.Inicio);
            var ate = DiaLocal(s.Fim ?? agora);
            // Limite de segurança: uma sessão esquecida aberta não marca anos inteiros.
            for (var dia = de; dia <= ate && dia <= de.AddDays(366); dia = dia.AddDays(1))
                dias.Add(dia);
        }

        return dias.Select(d => d.ToString("yyyy-MM-dd")).ToList();
    }

    private static DateTime DiaLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TimeZoneInfo.Local).Date;

    public async Task<IList<LinhaOverviewDto>> GetLinhasAsync(Guid clienteId, DateTime? dia = null)
    {
        if (dia is { } d)
            return await GetLinhasDoDiaAsync(clienteId, d);

        var linhas = await _context.Linhas
            .Where(l => l.ClienteId == clienteId && l.Ativo)
            .Include(l => l.Maquinas)
                .ThenInclude(ml => ml.Maquina)
            .OrderBy(l => l.Nome)
            .ToListAsync();

        var resultado = new List<LinhaOverviewDto>();

        foreach (var linha in linhas)
        {
            var maquinasDto = new List<MaquinaLinhaOverviewDto>();

            foreach (var ml in linha.Maquinas.Where(m => m.Ativo).OrderBy(m => m.Ordem))
            {
                var sessaoAtiva = await _context.Sessoes
                    .Include(s => s.Producoes)
                    .Include(s => s.Paradas)
                        .ThenInclude(p => p.Motivo)
                    .FirstOrDefaultAsync(s => s.MaquinaLinhaId == ml.Id && s.Status == StatusSessao.EmAndamento);

                Core.Entities.Tenant.Sessao? ultimaSessaoFinalizada = null;

                if (sessaoAtiva is null)
                {
                    ultimaSessaoFinalizada = await _context.Sessoes
                        .Include(s => s.Producoes)
                        .Include(s => s.Paradas)
                            .ThenInclude(p => p.Motivo)
                        .Where(s => s.MaquinaLinhaId == ml.Id && s.Status == StatusSessao.Finalizada)
                        .OrderByDescending(s => s.Fim)
                        .FirstOrDefaultAsync();
                }

                // WISE só pertence à máquina enquanto a coleta dela está em andamento (todos os dela, na ordem).
                var enderecosIpWise = sessaoAtiva?.AcompanhamentoId is { } acompanhamentoId
                    ? await _context.AcompanhamentoWises
                        .Where(w => w.AcompanhamentoId == acompanhamentoId)
                        .OrderBy(w => w.Numero)
                        .Select(w => w.EnderecoIp)
                        .ToListAsync()
                    : null;
                var enderecoIpWise = enderecosIpWise?.FirstOrDefault();
                var paradaEmCurso = sessaoAtiva?.Paradas.FirstOrDefault(p => !p.Fim.HasValue);
                var coletaAutomatica = sessaoAtiva?.AcompanhamentoId is not null;

                var sessaoParaOee = sessaoAtiva ?? ultimaSessaoFinalizada;
                var status = ResolverStatus(sessaoAtiva);
                OeeResultado? resultadoOee = null;

                if (sessaoParaOee is not null)
                {
                    // A velocidade é a da sessão (a escolhida ao iniciar), como no Dashboard e no
                    // detalhe: a do cadastro pode ter mudado depois e o card discordaria das outras telas.
                    resultadoOee = _oeeService.Calcular(sessaoParaOee, sessaoParaOee.VelocidadeNominal, ml.MedeProducao,
                        await _context.PeriodosSemComunicacaoAsync(sessaoParaOee));
                }
                var oee = resultadoOee?.Oee;

                maquinasDto.Add(new MaquinaLinhaOverviewDto(
                    Id: ml.Id.ToString(),
                    LinhaId: ml.LinhaId.ToString(),
                    MaquinaId: ml.MaquinaId.ToString(),
                    MaquinaNome: ml.Maquina.Nome,
                    MaquinaDescricao: ml.Maquina.Descricao,
                    TipoColeta: ml.TipoColeta.ToString(),
                    VelocidadeNominal: ml.VelocidadeNominal,
                    SobreVelocidade: ml.SobreVelocidade,
                    Critica: ml.Critica,
                    MedeProducao: ml.MedeProducao,
                    Ordem: ml.Ordem,
                    Ativo: ml.Ativo,
                    Status: status,
                    Oee: oee.HasValue ? Math.Round(oee.Value, 1) : null,
                    SessaoAtiva: sessaoAtiva is not null,
                    SessaoAtivaId: sessaoAtiva?.Id.ToString(),
                    UltimaSessaoFim: ultimaSessaoFinalizada?.Fim,
                    AcompanhamentoId: sessaoAtiva?.AcompanhamentoId?.ToString(),
                    MotivoParadaAtual: paradaEmCurso?.Motivo?.Nome,
                    ParadasSemMotivo: coletaAutomatica ? sessaoAtiva!.Paradas.Count(p => p.MotivoId is null) : 0,
                    EnderecoIpWise: enderecoIpWise,
                    Producao: resultadoOee?.Producao ?? 0,
                    Refugo: resultadoOee?.Refugo ?? 0,
                    TempoRodandoMs: resultadoOee?.TempoRodandoMs ?? 0,
                    TempoParadoMs: resultadoOee is null ? 0 : resultadoOee.TempoInternoMs + resultadoOee.TempoExternoMs,
                    QuantidadeWise: ml.Maquina.QuantidadeWise,
                    EnderecosIpWise: enderecosIpWise,
                    TipoColetaSessao: sessaoAtiva?.TipoColeta.ToString()
                ));
            }

            resultado.Add(new LinhaOverviewDto(
                Id: linha.Id.ToString(),
                ClienteId: linha.ClienteId.ToString(),
                Nome: linha.Nome,
                Ativo: linha.Ativo,
                Maquinas: maquinasDto
            ));
        }

        return resultado;
    }

    /// <summary>
    /// Overview de um dia: cada máquina com a sessão que tocou aquele dia (a última, se houve
    /// mais de uma), com OEE e totais dela; sem a situação ao vivo.
    /// </summary>
    private async Task<IList<LinhaOverviewDto>> GetLinhasDoDiaAsync(Guid clienteId, DateTime dia)
    {
        var inicioDia = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(dia.Date, DateTimeKind.Unspecified), TimeZoneInfo.Local);
        var fimDia = inicioDia.AddDays(1);
        var agora = DateTime.UtcNow;

        var linhas = await _context.Linhas
            .Where(l => l.ClienteId == clienteId && l.Ativo)
            .Include(l => l.Maquinas)
                .ThenInclude(ml => ml.Maquina)
            .OrderBy(l => l.Nome)
            .ToListAsync();

        var resultado = new List<LinhaOverviewDto>();
        foreach (var linha in linhas)
        {
            var maquinasDto = new List<MaquinaLinhaOverviewDto>();
            foreach (var ml in linha.Maquinas.Where(m => m.Ativo).OrderBy(m => m.Ordem))
            {
                // Sessão que tocou o dia: começou antes do fim do dia e terminou (ou ainda roda) depois do início.
                var sessao = await _context.Sessoes
                    .Include(s => s.Producoes)
                    .Include(s => s.Paradas)
                        .ThenInclude(p => p.Motivo)
                    .Where(s => s.MaquinaLinhaId == ml.Id && s.Inicio < fimDia && (s.Fim == null || s.Fim > inicioDia))
                    .OrderByDescending(s => s.Inicio)
                    .FirstOrDefaultAsync();

                double? oee = null;
                SessaoDoDiaDto? sessaoDia = null;
                if (sessao is not null)
                {
                    var r = _oeeService.Calcular(sessao, sessao.VelocidadeNominal, ml.MedeProducao,
                        await _context.PeriodosSemComunicacaoAsync(sessao));
                    oee = r.Oee;
                    sessaoDia = new SessaoDoDiaDto(
                        sessao.Id.ToString(), sessao.Inicio, sessao.Fim,
                        sessao.Status == StatusSessao.EmAndamento,
                        r.Producao, r.Refugo, r.TempoRodandoMs, r.TempoInternoMs + r.TempoExternoMs);
                }

                maquinasDto.Add(new MaquinaLinhaOverviewDto(
                    Id: ml.Id.ToString(),
                    LinhaId: ml.LinhaId.ToString(),
                    MaquinaId: ml.MaquinaId.ToString(),
                    MaquinaNome: ml.Maquina.Nome,
                    MaquinaDescricao: ml.Maquina.Descricao,
                    TipoColeta: ml.TipoColeta.ToString(),
                    VelocidadeNominal: ml.VelocidadeNominal,
                    SobreVelocidade: ml.SobreVelocidade,
                    Critica: ml.Critica,
                    MedeProducao: ml.MedeProducao,
                    Ordem: ml.Ordem,
                    Ativo: ml.Ativo,
                    Status: "SemSessao",
                    Oee: oee.HasValue ? Math.Round(oee.Value, 1) : null,
                    SessaoAtiva: false,
                    SessaoAtivaId: null,
                    UltimaSessaoFim: sessao?.Fim ?? (sessao is null ? null : agora),
                    QuantidadeWise: ml.Maquina.QuantidadeWise,
                    SessaoDia: sessaoDia));
            }

            resultado.Add(new LinhaOverviewDto(
                Id: linha.Id.ToString(),
                ClienteId: linha.ClienteId.ToString(),
                Nome: linha.Nome,
                Ativo: linha.Ativo,
                Maquinas: maquinasDto));
        }

        return resultado;
    }

    private static string ResolverStatus(
        SmartLine.Core.Entities.Tenant.Sessao? sessaoAtiva)
    {
        if (sessaoAtiva is null) return "SemSessao";

        var paradaAtiva = sessaoAtiva.Paradas.FirstOrDefault(p => !p.Fim.HasValue);
        if (paradaAtiva is null) return "Rodando";

        if (paradaAtiva.Motivo is null) return "ParadaInterna";

        return paradaAtiva.Motivo.Tipo switch
        {
            TipoParada.Interna   => "ParadaInterna",
            TipoParada.Externa   => "ParadaExterna",
            TipoParada.Planejada => "ParadaPlanejada",
            _ => "Rodando"
        };
    }
}