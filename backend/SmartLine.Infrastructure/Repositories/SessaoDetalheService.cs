using Microsoft.EntityFrameworkCore;
using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Enums;
using SmartLine.Core.Interfaces;
using SmartLine.Infrastructure.Data;

namespace SmartLine.Infrastructure.Repositories;

public class SessaoDetalheService : ISessaoDetalheService
{
    /// <summary>
    /// Soma a produção de cada hora cheia e marca o ponto no <b>início</b> da hora: o produzido
    /// das 14:00 às 14:59 aparece às 14:00, inclusive a hora ainda em andamento (com o parcial
    /// até agora). Uma gravação exatamente na hora cheia (ex.: 15:00, que traz o produzido das
    /// 14:55 às 15:00) é da hora que terminou.
    /// </summary>
    public static List<PontoProducaoDto> PorHora(IEnumerable<PontoProducaoDto> pontos) =>
        pontos
            .GroupBy(p => FimDaHora(p.Hora).AddHours(-1))
            .OrderBy(g => g.Key)
            .Select(g => new PontoProducaoDto(g.Key, g.Sum(p => p.Quantidade)))
            .ToList();

    /// <summary>
    /// Tempo parado por hora da sessão, por tipo: uma entrada por hora, do início da sessão até
    /// o fim (ou agora), inclusive as horas sem parada. Uma parada que atravessa horas entra
    /// em cada uma com o pedaço dela; a parada em curso conta até agora.
    /// </summary>
    public static List<ParadaPorHoraDto> ParadasPorHora(IEnumerable<Parada> paradas, DateTime inicioSessao, DateTime fimSessao)
    {
        var horas = new SortedDictionary<DateTime, double[]>(); // [interna, externa, planejada]
        for (var h = InicioDaHora(inicioSessao); h < fimSessao; h = h.AddHours(1))
            horas[h] = new double[3];

        foreach (var parada in paradas)
        {
            var inicio = parada.Inicio < inicioSessao ? inicioSessao : parada.Inicio;
            var fim = parada.Fim ?? fimSessao;
            if (fim > fimSessao) fim = fimSessao;
            var indice = parada.TipoEfetivo() switch
            {
                TipoParada.Externa => 1,
                TipoParada.Planejada => 2,
                _ => 0
            };

            for (var h = InicioDaHora(inicio); h < fim; h = h.AddHours(1))
            {
                var trecho = (Min(fim, h.AddHours(1)) - Max(inicio, h)).TotalMilliseconds;
                if (trecho <= 0) continue;
                if (!horas.TryGetValue(h, out var tempos))
                    horas[h] = tempos = new double[3];
                tempos[indice] += trecho;
            }
        }

        return horas
            .Select(h => new ParadaPorHoraDto(h.Key, Math.Round(h.Value[0]), Math.Round(h.Value[1]), Math.Round(h.Value[2])))
            .ToList();
    }

    /// <summary>
    /// Tempo parado e quantidade de paradas por motivo, do maior tempo para o menor. Sem motivo
    /// fica num grupo só ("Sem motivo", Interna). A parada em curso conta até <paramref name="agora"/>.
    /// </summary>
    public static List<ParadaPorMotivoDto> ParadasPorMotivo(IEnumerable<Parada> paradas, DateTime agora) =>
        paradas
            .GroupBy(p => p.MotivoId)
            .Select(g =>
            {
                var primeira = g.First();
                return new ParadaPorMotivoDto(
                    g.Key?.ToString(),
                    primeira.Motivo?.Nome ?? "Sem motivo",
                    primeira.TipoEfetivo().ToString(),
                    Math.Round(g.Sum(p => Math.Max(0, ((p.Fim ?? agora) - p.Inicio).TotalMilliseconds))),
                    g.Count());
            })
            .OrderByDescending(m => m.DuracaoMs)
            .ThenBy(m => m.Motivo)
            .ToList();

    /// <summary>
    /// Pontos do gráfico de produção: a diferença entre apontamentos consecutivos (o primeiro,
    /// leitura inicial, não entra). No Semi Automático, gravado a cada 5 min, fica por hora como
    /// no Manual, e a hora em andamento vem marcada como parcial. A produção feita sem comunicação
    /// (leituras marcadas, gravadas na volta) fica em <see cref="PontoProducaoDto.SemComunicacao"/>,
    /// dividida pelas horas do período em proporção ao tempo de cada uma.
    /// </summary>
    public static List<PontoProducaoDto> ProducaoPorHora(Sessao sessao, DateTime agora, IEnumerable<PeriodoSemComunicacao>? semComunicacao = null)
    {
        var producaoOrdenada = sessao.Producoes.OrderBy(p => p.Hora).ToList();
        var periodos = semComunicacao?.Where(p => p.Fim is not null).ToList() ?? [];
        var pontos = new List<PontoProducaoDto>();
        var semComunicacaoPorHora = new Dictionary<DateTime, int>();
        for (var i = 1; i < producaoOrdenada.Count; i++)
        {
            var leitura = producaoOrdenada[i];
            var diferenca = Math.Max(0, leitura.Quantidade - producaoOrdenada[i - 1].Quantidade);
            if (!leitura.SemComunicacao)
            {
                pontos.Add(new PontoProducaoDto(leitura.Hora, diferenca));
                continue;
            }

            // O período que terminou nesta leitura (gravada no instante da volta; até 1 s de folga).
            var periodo = periodos
                .Where(p => p.Fim <= leitura.Hora && p.Fim >= leitura.Hora.AddSeconds(-1))
                .OrderByDescending(p => p.Fim)
                .FirstOrDefault();
            var de = periodo is null ? leitura.Hora : Max(periodo.Inicio, sessao.Inicio);
            foreach (var (hora, quantidade) in DividirPorHora(diferenca, de, leitura.Hora))
                semComunicacaoPorHora[hora] = semComunicacaoPorHora.GetValueOrDefault(hora) + quantidade;
        }

        if (!ColetaContinua(sessao))
            return pontos;

        pontos = PorHora(pontos);
        foreach (var (hora, quantidade) in semComunicacaoPorHora)
        {
            var indice = pontos.FindIndex(p => p.Hora == hora);
            if (indice >= 0) pontos[indice] = pontos[indice] with { SemComunicacao = pontos[indice].SemComunicacao + quantidade };
            else pontos.Add(new PontoProducaoDto(hora, 0, SemComunicacao: quantidade));
        }

        // Toda hora da sessão aparece no gráfico, mesmo sem produção (fica em zero): da hora do
        // início até a hora do fim (sessão finalizada) ou da última gravação (em andamento — a
        // hora atual entra quando a primeira gravação dela chegar). Fim exatamente na hora cheia
        // (16:00) não abre a hora seguinte.
        var ate = sessao.Fim ?? producaoOrdenada.LastOrDefault()?.Hora ?? sessao.Inicio;
        var ultimaHora = InicioDaHora(ate > sessao.Inicio ? ate.AddTicks(-1) : sessao.Inicio);
        for (var hora = InicioDaHora(sessao.Inicio); hora <= ultimaHora; hora = hora.AddHours(1))
        {
            if (pontos.All(p => p.Hora != hora))
                pontos.Add(new PontoProducaoDto(hora, 0));
        }
        pontos = pontos.OrderBy(p => p.Hora).ToList();

        return sessao.Status == StatusSessao.EmAndamento
            ? pontos.Select(p => p.Hora.AddHours(1) > agora ? p with { Parcial = true } : p).ToList()
            : pontos;
    }

    /// <summary>
    /// Divide uma quantidade pelas horas de um intervalo, em proporção ao tempo de cada hora
    /// (cada uma marcada no início dela). As sobras do arredondamento vão para as horas com
    /// mais tempo, e a soma fecha exatamente com a quantidade.
    /// </summary>
    public static List<(DateTime Hora, int Quantidade)> DividirPorHora(int quantidade, DateTime de, DateTime ate)
    {
        if (quantidade <= 0)
            return [];
        if (ate <= de)
            return [(FimDaHora(ate).AddHours(-1), quantidade)];

        var pedacos = new List<(DateTime Hora, double Ms)>();
        for (var hora = InicioDaHora(de); hora < ate; hora = hora.AddHours(1))
        {
            var ms = (Min(hora.AddHours(1), ate) - Max(hora, de)).TotalMilliseconds;
            if (ms > 0) pedacos.Add((hora, ms));
        }

        var total = pedacos.Sum(p => p.Ms);
        var partes = pedacos
            .Select(p => (p.Hora, Exato: quantidade * p.Ms / total))
            .Select(p => (p.Hora, p.Exato, Inteiro: (int)Math.Floor(p.Exato)))
            .ToList();
        var sobra = quantidade - partes.Sum(p => p.Inteiro);
        var comSobra = partes
            .OrderByDescending(p => p.Exato - p.Inteiro)
            .ThenByDescending(p => p.Exato)
            .Take(sobra)
            .Select(p => p.Hora)
            .ToHashSet();

        return partes
            .Select(p => (p.Hora, p.Inteiro + (comSobra.Contains(p.Hora) ? 1 : 0)))
            .Where(p => p.Item2 > 0)
            .ToList();
    }

    private static DateTime InicioDaHora(DateTime t) => new(t.Year, t.Month, t.Day, t.Hour, 0, 0, t.Kind);
    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
    private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;

    private static DateTime FimDaHora(DateTime t)
    {
        var inicio = new DateTime(t.Year, t.Month, t.Day, t.Hour, 0, 0, t.Kind);
        return inicio == t ? t : inicio.AddHours(1);
    }

    private readonly SmartLineDbContext _context;
    private readonly IOeeService _oeeService;

    public SessaoDetalheService(SmartLineDbContext context, IOeeService oeeService)
    {
        _context = context;
        _oeeService = oeeService;
    }

    public async Task<SessaoDetalheDto?> GetUltimaSessaoDetalheAsync(Guid maquinaLinhaId)
    {
        var sessao = await SessoesCompletas()
            .Where(s => s.MaquinaLinhaId == maquinaLinhaId)
            .OrderByDescending(s => s.Status == StatusSessao.EmAndamento ? 1 : 0)
            .ThenByDescending(s => s.Inicio)
            .FirstOrDefaultAsync();

        return sessao is null ? null : await MontarAsync(sessao);
    }

    public async Task<SessaoDetalheDto?> GetSessaoDetalheAsync(Guid sessaoId)
    {
        var sessao = await SessoesCompletas().FirstOrDefaultAsync(s => s.Id == sessaoId);
        return sessao is null ? null : await MontarAsync(sessao);
    }

    private IQueryable<Sessao> SessoesCompletas() =>
        _context.Sessoes
            .Include(s => s.Producoes)
            .Include(s => s.Paradas)
                .ThenInclude(p => p.Motivo)
            .Include(s => s.SessoesCampo)
                .ThenInclude(sc => sc.CampoMaquina)
            .Include(s => s.LeiturasExtra);

    private async Task<SessaoDetalheDto?> MontarAsync(Sessao sessao)
    {
        var maquinaLinha = await _context.MaquinasLinha
            .Include(ml => ml.Maquina)
            .FirstOrDefaultAsync(ml => ml.Id == sessao.MaquinaLinhaId);

        if (maquinaLinha is null) return null;

        var semComunicacao = await _context.PeriodosSemComunicacaoAsync(sessao);
        var oeeResultado = _oeeService.Calcular(sessao, sessao.VelocidadeNominal, maquinaLinha.MedeProducao, semComunicacao);

        // Confiabilidade (decisão de 21/10): "falha" é parada INTERNA. Uma parada externa (falta
        // de produto, saída bloqueada) não é falha da máquina, então não entra no MTBF nem no MTTR.
        //   MTTR = tempo parado interno ÷ nº de paradas internas (finalizadas)
        //   MTBF = tempo rodando ÷ nº de paradas internas (finalizadas)
        // As externas ganham uma estatística própria, sem chamar de MTBF:
        //   intervalo médio entre paradas externas = tempo rodando ÷ nº de paradas externas.
        var paradasInternas = sessao.Paradas
            .Where(p => p.Fim.HasValue && p.TipoEfetivo() == TipoParada.Interna)
            .ToList();
        var paradasExternas = sessao.Paradas
            .Where(p => p.Fim.HasValue && p.TipoEfetivo() == TipoParada.Externa)
            .ToList();

        double? mttrMs = null;
        double? mtbfMs = null;
        double? intervaloMedioExternasMs = null;

        if (paradasInternas.Count > 0)
        {
            var somaDuracaoInternas = paradasInternas.Sum(p => (p.Fim!.Value - p.Inicio).TotalMilliseconds);
            mttrMs = somaDuracaoInternas / paradasInternas.Count;
            mtbfMs = oeeResultado.TempoRodandoMs / paradasInternas.Count;
        }

        if (paradasExternas.Count > 0)
            intervaloMedioExternasMs = oeeResultado.TempoRodandoMs / paradasExternas.Count;

        // Campos extras para o gráfico — cada apontamento é sempre o valor ACUMULADO
        // (leitura bruta do contador), não um incremento desde a leitura anterior.
        // Pra virar "quanto foi produzido/registrado NAQUELA hora", calculamos a diferença
        // entre um apontamento e o anterior. O primeiro apontamento (leitura inicial) não
        // tem "hora anterior" pra comparar, então não entra no gráfico.
        var camposExtras = sessao.SessoesCampo
            .Select(sc => sc.CampoMaquina)
            .Distinct()
            .Select(campo =>
            {
                var leiturasOrdenadas = sessao.LeiturasExtra
                    .Where(le => le.CampoMaquinaId == campo.Id)
                    .OrderBy(le => le.Hora)
                    .ToList();

                var pontos = new List<PontoExtraDto>();
                for (var i = 1; i < leiturasOrdenadas.Count; i++)
                {
                    var diferenca = leiturasOrdenadas[i].Valor - leiturasOrdenadas[i - 1].Valor;
                    pontos.Add(new PontoExtraDto(leiturasOrdenadas[i].Hora, Math.Max(0, diferenca)));
                }

                return new CampoGraficoDto(campo.Id.ToString(), campo.Nome, campo.Unidade, pontos);
            })
            .ToList();

        var pontosProducao = ProducaoPorHora(sessao, DateTime.UtcNow, semComunicacao);

        // Gráficos de paradas: a parada em curso conta até agora (como no OEE).
        var agoraGraficos = DateTime.UtcNow;

        // Timeline de eventos: início e fim da medição, marchas, paradas e trechos sem comunicação.
        var eventos = new List<EventoTimelineDto>();

        eventos.Add(new EventoTimelineDto("Inicio", sessao.Inicio, null, null, null, null));
        eventos.Add(new EventoTimelineDto("Marcha", sessao.Inicio, null, null, null, null));
        // MotivoNome diz como terminou: "ViradaDoDia" (continua na sessão do dia seguinte) ou "Manual".
        if (sessao.Fim is { } fimSessao)
            eventos.Add(new EventoTimelineDto("Fim", fimSessao, sessao.MotivoFechamento?.ToString(), null, null, null));

        // Uma parada que continua noutra no mesmo instante (reclassificação da coleta automática,
        // virada do dia) não teve marcha no meio.
        var iniciosDeParada = sessao.Paradas.Select(p => p.Inicio).ToHashSet();

        foreach (var parada in sessao.Paradas.OrderBy(p => p.Inicio))
        {
            // Em curso: o tempo até agora (a tela atualiza a cada 5 min).
            var duracao = ((parada.Fim ?? agoraGraficos) - parada.Inicio).TotalMilliseconds;

            eventos.Add(new EventoTimelineDto(
                "Parada",
                parada.Inicio,
                parada.Motivo?.Nome,
                parada.Motivo?.Tipo.ToString(),
                duracao,
                parada.FotoPath,
                parada.Id.ToString(),
                parada.MotivoId?.ToString(),
                EmAndamento: !parada.Fim.HasValue
            ));

            if (parada.Fim.HasValue && !iniciosDeParada.Contains(parada.Fim.Value))
            {
                eventos.Add(new EventoTimelineDto("Marcha", parada.Fim.Value, null, null, null, null));
            }
        }

        // Sem comunicação (coleta automática): trecho próprio, nem marcha nem parada. A marcha que
        // "começaria" no início do período não aconteceu; ela volta no fim (se não for parada).
        foreach (var periodo in semComunicacao)
        {
            var inicioPeriodo = Max(periodo.Inicio, sessao.Inicio);
            var fimPeriodo = periodo.Fim is { } f && (sessao.Fim is null || f < sessao.Fim) ? f : (DateTime?)null;
            eventos.RemoveAll(e => e.Tipo == "Marcha" && e.Horario == inicioPeriodo);
            // Termina na volta, no fim da sessão (virada) ou, ainda fora, conta até agora.
            var ateQuando = fimPeriodo ?? sessao.Fim ?? agoraGraficos;
            eventos.Add(new EventoTimelineDto(
                "SemComunicacao",
                inicioPeriodo,
                null,
                null,
                (ateQuando - inicioPeriodo).TotalMilliseconds,
                null,
                EmAndamento: fimPeriodo is null && sessao.Fim is null));
            if (fimPeriodo is { } volta && !iniciosDeParada.Contains(volta))
                eventos.Add(new EventoTimelineDto("Marcha", volta, null, null, null, null));
        }

        // No mesmo instante: início antes de tudo, marcha depois de parada/sem comunicação, fim por último.
        eventos = eventos.OrderBy(e => e.Horario).ThenBy(e => e.Tipo switch { "Inicio" => -1, "Marcha" => 1, "Fim" => 2, _ => 0 }).ToList();

        return new SessaoDetalheDto(
            SessaoId: sessao.Id.ToString(),
            MaquinaNome: maquinaLinha.Maquina.Nome,
            Inicio: sessao.Inicio,
            Fim: sessao.Fim,
            Status: sessao.Status.ToString(),
            VelocidadeNominal: sessao.VelocidadeNominal,
            SobreVelocidade: sessao.SobreVelocidade,
            Oee: oeeResultado.Oee,
            Eficiencia: oeeResultado.Performance,
            Disponibilidade: oeeResultado.Disponibilidade,
            Qualidade: oeeResultado.Qualidade,
            TempoRodandoMs: oeeResultado.TempoRodandoMs,
            TempoParadoMs: oeeResultado.TempoInternoMs + oeeResultado.TempoExternoMs,
            Producao: oeeResultado.Producao,
            Refugo: oeeResultado.Refugo,
            MttrMs: mttrMs,
            MtbfMs: mtbfMs,
            CamposExtras: camposExtras,
            PontosProducao: pontosProducao,
            Eventos: eventos,
            MaquinaId: maquinaLinha.MaquinaId.ToString(),
            TipoColeta: sessao.TipoColeta.ToString(),
            ParadasPorHora: ParadasPorHora(sessao.Paradas, sessao.Inicio, sessao.Fim ?? agoraGraficos),
            ParadasPorMotivo: ParadasPorMotivo(sessao.Paradas, agoraGraficos),
            IntervaloMedioExternasMs: intervaloMedioExternasMs,
            TempoTotalMs: oeeResultado.TempoTotalMs,
            TempoPlanejadoMs: oeeResultado.TempoPlanejadoMs,
            TempoDisponivelMs: oeeResultado.TempoDisponivelMs,
            TempoInternoMs: oeeResultado.TempoInternoMs,
            TempoExternoMs: oeeResultado.TempoExternoMs,
            TempoSemComunicacaoMs: oeeResultado.TempoSemComunicacaoMs,
            NumParadas: oeeResultado.NumParadas,
            NumParadasInternas: oeeResultado.NumParadasInternas,
            NumParadasExternas: oeeResultado.NumParadasExternas,
            NumParadasPlanejadas: oeeResultado.NumParadasPlanejadas,
            PicoProducaoHora: PicoProducaoPorHora(sessao)
        );
    }

    /// <summary>
    /// Ritmo de cada trecho entre dois apontamentos consecutivos, em garrafas/h (diferença ÷ horas),
    /// na ordem. No Semi Automático (gravação a cada 5 min) é a velocidade momentânea da máquina;
    /// no Manual, o ritmo entre dois apontamentos (só trechos de 20 min ou mais). O trecho fechado
    /// por uma leitura da volta da comunicação não entra: a produção dele foi feita sem comunicação.
    /// </summary>
    public static List<(DateTime Hora, double Ritmo)> RitmosPorTrecho(Sessao sessao)
    {
        var leituras = sessao.Producoes.OrderBy(p => p.Hora).ToList();
        var minimoHoras = ColetaContinua(sessao) ? 1d / 60 : 20d / 60;
        var ritmos = new List<(DateTime, double)>();
        for (var i = 1; i < leituras.Count; i++)
        {
            if (leituras[i].SemComunicacao) continue;
            var horas = (leituras[i].Hora - leituras[i - 1].Hora).TotalHours;
            if (horas < minimoHoras) continue;
            var diferenca = Math.Max(0, leituras[i].Quantidade - leituras[i - 1].Quantidade);
            ritmos.Add((leituras[i].Hora, diferenca / horas));
        }
        return ritmos;
    }

    /// <summary>
    /// Pico de produção da sessão, em garrafas/h (o traço pontilhado do V-Graph): a maior
    /// velocidade momentânea vista na medição (o maior ritmo de <see cref="RitmosPorTrecho"/>).
    /// Nulo enquanto não houve produção.
    /// </summary>
    public static int? PicoProducaoPorHora(Sessao sessao)
    {
        var comProducao = RitmosPorTrecho(sessao).Where(r => r.Ritmo > 0).ToList();
        return comProducao.Count == 0 ? null : (int)Math.Round(comProducao.Max(r => r.Ritmo));
    }

    /// <summary>
    /// Sessão gravada pelo próprio sistema a cada 5 min — Semi Automático (WISE) ou Automático
    /// (PLC) —, em vez de apontada à mão. As duas gravam a produção do mesmo jeito, então o
    /// gráfico por hora e o ritmo se calculam igual.
    /// </summary>
    private static bool ColetaContinua(Sessao sessao) => sessao.TipoColeta != TipoColeta.Manual;

    /// <summary>
    /// Velocidade agora da máquina, em garrafas/h (a linha "Ritmo real" do V-Graph ao vivo): o ritmo
    /// do último trecho gravado no Semi Automático. A coleta não grava leitura quando não houve
    /// produção, então última gravação com mais de 10 min (duas gravações vazias) quer dizer
    /// máquina parada: zero. Nulo no Manual, com a medição finalizada ou sem comunicação em aberto
    /// (<paramref name="semComunicacao"/>) — aí o Overview usa a média da medição.
    /// </summary>
    public static int? RitmoAgoraPorHora(Sessao sessao, DateTime agora, bool semComunicacao = false)
    {
        if (!ColetaContinua(sessao) || sessao.Status != StatusSessao.EmAndamento || semComunicacao) return null;
        var ritmos = RitmosPorTrecho(sessao);
        if (ritmos.Count == 0) return null;
        var (hora, ritmo) = ritmos[^1];
        return agora - hora > TimeSpan.FromMinutes(10) ? 0 : (int)Math.Round(ritmo);
    }
}
