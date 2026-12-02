using Microsoft.EntityFrameworkCore;
using SmartLine.Core.Coleta;
using SmartLine.Core.Entities.Global;
using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Enums;
using SmartLine.Core.Interfaces;
using SmartLine.Core.Iot;
using SmartLine.Infrastructure.Data;

namespace SmartLine.Infrastructure.Repositories;

public class AcompanhamentoService : IAcompanhamentoService
{
    private readonly SmartLineDbContext _context;
    private readonly IRegrasPadraoService _regrasPadrao;
    private readonly TimeProvider _tempo;
    private readonly OpcoesColetaIot _opcoes;

    public AcompanhamentoService(
        SmartLineDbContext context,
        IRegrasPadraoService regrasPadrao,
        TimeProvider tempo,
        OpcoesColetaIot opcoes)
    {
        _context = context;
        _regrasPadrao = regrasPadrao;
        _tempo = tempo;
        _opcoes = opcoes;
    }

    // ── Iniciar ─────────────────────────────────────────────────────

    public async Task<ResultadoIniciarAcompanhamento> IniciarAsync(
        Guid usuarioId,
        IniciarAcompanhamentoRequest request,
        CancellationToken cancellationToken = default)
    {
        var ml = await _context.MaquinasLinha
            .FirstOrDefaultAsync(x => x.Id == request.MaquinaLinhaId, cancellationToken);

        // Os WISE do pedido com o IP já normalizado (nulo = inválido), na ordem do número
        var wises = request.WisesDoPedido()
            .OrderBy(w => w.Numero)
            .Select(w => (Pedido: w, Ip: EnderecoRede.Normalizar(w.EnderecoIp)))
            .ToList();
        var erro = await ValidarAsync(ml, request, wises, cancellationToken);
        if (erro is not null)
            return new ResultadoIniciarAcompanhamento(null, erro);

        var agora = _tempo.GetUtcNow().UtcDateTime;
        var acompanhamento = new Acompanhamento
        {
            Id = Guid.NewGuid(),
            MaquinaLinhaId = ml!.Id,
            UsuarioId = usuarioId,
            IniciadoEm = agora,
            // O IP do WISE 1 fica também na coluna antiga (telas que mostram "o WISE da máquina")
            EnderecoIpWise = wises[0].Ip,
            TempoDeteccaoParadaSegundos = ml.TempoDeteccaoParadaSegundos,
            Canais = wises.SelectMany(w => w.Pedido.Canais.Select(c => new AcompanhamentoCanal
            {
                Id = Guid.NewGuid(),
                NumeroWise = w.Pedido.Numero,
                Canal = c.Canal,
                Multiplicador = MapaWise.Definicao(c.Canal).Tipo == TipoCanal.Contador ? c.Multiplicador : 1
            })).ToList(),
            Wises = wises.Select(w => new AcompanhamentoWise
            {
                Id = Guid.NewGuid(),
                Numero = w.Pedido.Numero,
                EnderecoIp = w.Ip!,
                EmUso = true
            }).ToList()
        };
        _context.Acompanhamentos.Add(acompanhamento);

        var sessao = NovaSessao(
            acompanhamento, agora,
            request.VelocidadeNominal ?? ml.VelocidadeNominal,
            request.SobreVelocidade ?? ml.SobreVelocidade,
            ml.MedeProducao ? request.ProducaoInicial ?? 0 : 0,
            request.Computador);
        _context.Sessoes.Add(sessao);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Índices únicos "um acompanhamento em andamento por máquina" e "um por WISE":
            // outra estação iniciou nesta máquina, ou com este WISE, entre a validação e a gravação.
            _context.ChangeTracker.Clear();
            return new ResultadoIniciarAcompanhamento(null,
                "Outra estação iniciou uma medição nesta máquina ou com este WISE agora há pouco. Atualize e tente de novo.");
        }

        return new ResultadoIniciarAcompanhamento(
            new AcompanhamentoIniciadoDto(acompanhamento.Id, ml.Id, sessao.Id), null);
    }

    private async Task<string?> ValidarAsync(
        MaquinaLinha? ml,
        IniciarAcompanhamentoRequest request,
        IReadOnlyList<(WiseMedicaoRequest Pedido, string? Ip)> wises,
        CancellationToken cancellationToken)
    {
        if (ml is null || !ml.Ativo)
            return "Máquina não encontrada ou inativa.";

        if (request.ProducaoInicial < 0)
            return "A produção até então não pode ser negativa.";

        var varios = wises.Count > 1;
        string Nome(WiseMedicaoRequest w) => varios ? $"WISE {w.Numero}" : "WISE";

        if (wises.Any(w => !EntradaWise.NumeroValido(w.Pedido.Numero)))
            return $"O número do WISE vai de 1 a {EntradaWise.Maximo}.";
        if (wises.Select(w => w.Pedido.Numero).Distinct().Count() != wises.Count)
            return "Há dois WISE com o mesmo número no pedido.";

        foreach (var (pedido, ip) in wises)
        {
            if (string.IsNullOrWhiteSpace(pedido.EnderecoIp))
                return varios ? $"Informe o IP do {Nome(pedido)}." : "Informe o IP do WISE instalado nesta máquina.";
            if (ip is null)
                return $"IP do {Nome(pedido)} inválido: \"{pedido.EnderecoIp.Trim()}\". Use o formato 192.168.10.21.";
            if (!await _context.Wises.AnyAsync(w => w.EnderecoIp == ip, cancellationToken))
                return $"O WISE {ip} não está cadastrado. O cadastro é em Configurações → Dispositivos IoT.";
        }
        if (wises.Select(w => w.Ip).Distinct().Count() != wises.Count)
            return "O mesmo WISE foi escolhido mais de uma vez: cada posição da máquina precisa de um aparelho diferente.";

        // Só esta máquina: as outras da linha continuam livres (inclusive para o Manual).
        var ocupada =
            await _context.Acompanhamentos.AnyAsync(a => a.FinalizadoEm == null && a.MaquinaLinhaId == ml.Id, cancellationToken)
            || await _context.Sessoes.AnyAsync(s => s.Status == StatusSessao.EmAndamento && s.MaquinaLinhaId == ml.Id, cancellationToken);
        if (ocupada)
            return "Já existe uma medição em andamento nesta máquina.";

        // Um WISE mede uma máquina por vez: fica livre quando a outra coleta for finalizada.
        foreach (var (_, ip) in wises)
        {
            var emUso = await _context.AcompanhamentoWises
                .AsNoTracking()
                .Where(w => w.EmUso && w.EnderecoIp == ip)
                .Select(w => new
                {
                    Maquina = w.Acompanhamento.MaquinaLinha.Maquina.Nome,
                    Linha = w.Acompanhamento.MaquinaLinha.Linha.Nome,
                    Cliente = w.Acompanhamento.MaquinaLinha.Linha.Cliente.Nome
                })
                .FirstOrDefaultAsync(cancellationToken);
            if (emUso is not null)
                return $"O WISE {ip} está em uso na medição da {emUso.Maquina} ({emUso.Linha} · {emUso.Cliente}). " +
                       "Finalize aquela medição antes de usar este WISE aqui.";
        }

        // A validação dos canais e das regras é a mesma que o coletor vai usar: montar a
        // configuração de verdade garante que o que foi aceito aqui roda lá.
        try
        {
            await MontarConfiguracaoAsync(
                ml,
                wises.SelectMany(w => w.Pedido.Canais.Select(c => new CanalMedicao(c.Canal, c.Multiplicador, w.Pedido.Numero))),
                ml.TempoDeteccaoParadaSegundos,
                cancellationToken);
            return null;
        }
        catch (ArgumentException ex)
        {
            return ex.ParamName is null ? ex.Message : ex.Message.Replace($" (Parameter '{ex.ParamName}')", "");
        }
        catch (InvalidOperationException ex)
        {
            return $"Regras de classificação inconsistentes: {ex.Message}";
        }
    }

    // ── Finalizar ───────────────────────────────────────────────────

    public async Task<ResultadoFinalizacao> FinalizarAsync(
        Guid acompanhamentoId,
        Guid usuarioId,
        bool podeFinalizarDeOutros,
        CancellationToken cancellationToken = default)
    {
        var acompanhamento = await _context.Acompanhamentos
            .FirstOrDefaultAsync(a => a.Id == acompanhamentoId, cancellationToken);

        if (acompanhamento is null)
            return ResultadoFinalizacao.NaoEncontrado;
        if (acompanhamento.FinalizadoEm is not null)
            return ResultadoFinalizacao.JaFinalizado;
        if (acompanhamento.UsuarioId != usuarioId && !podeFinalizarDeOutros)
            return ResultadoFinalizacao.SemPermissao;

        var agora = _tempo.GetUtcNow().UtcDateTime;
        acompanhamento.FinalizadoEm = agora;
        acompanhamento.FinalizadoPorId = usuarioId;
        // Os WISE ficam livres para outra máquina (o IP fica como histórico)
        await _context.AcompanhamentoWises
            .Where(w => w.AcompanhamentoId == acompanhamentoId)
            .ExecuteUpdateAsync(s => s.SetProperty(w => w.EmUso, false), cancellationToken);

        var sessao = await _context.Sessoes
            .Include(s => s.Paradas)
            .FirstOrDefaultAsync(s => s.AcompanhamentoId == acompanhamentoId
                                      && s.Status == StatusSessao.EmAndamento, cancellationToken);
        if (sessao is not null)
        {
            foreach (var parada in sessao.Paradas.Where(p => p.Fim is null))
                parada.Fim = agora;

            sessao.Fim = agora;
            sessao.Status = StatusSessao.Finalizada;
            sessao.MotivoFechamento = MotivoFechamentoSessao.Manual;
        }

        var periodosAbertos = await _context.PeriodosSemComunicacao
            .Where(p => p.MaquinaLinhaId == acompanhamento.MaquinaLinhaId && p.Fim == null)
            .ToListAsync(cancellationToken);
        foreach (var periodo in periodosAbertos)
            periodo.Fim = agora;

        await _context.SaveChangesAsync(cancellationToken);
        return ResultadoFinalizacao.Finalizado;
    }

    public async Task<UltimaConfiguracaoIotDto?> UltimaConfiguracaoAsync(Guid maquinaLinhaId, CancellationToken cancellationToken = default)
    {
        var ultimo = await _context.Acompanhamentos
            .AsNoTracking()
            .Where(a => a.MaquinaLinhaId == maquinaLinhaId)
            .OrderByDescending(a => a.IniciadoEm)
            .Select(a => new
            {
                a.IniciadoEm,
                a.EnderecoIpWise,
                Wises = a.Wises.OrderBy(w => w.Numero).Select(w => new { w.Numero, w.EnderecoIp }).ToList(),
                Canais = a.Canais.OrderBy(c => c.NumeroWise).ThenBy(c => c.Canal).Select(c => new { c.NumeroWise, c.Canal, c.Multiplicador }).ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (ultimo is null)
            return null;

        // Medição anterior à tabela de WISE (só EnderecoIpWise): vale como WISE 1.
        List<(int Numero, string EnderecoIp)> wises = ultimo.Wises.Count > 0
            ? ultimo.Wises.Select(w => (w.Numero, w.EnderecoIp)).ToList()
            : [(1, ultimo.EnderecoIpWise ?? "")];

        return new UltimaConfiguracaoIotDto(
            ultimo.IniciadoEm,
            wises.Select(w => new WiseMedicaoRequest(
                w.Numero,
                w.EnderecoIp,
                ultimo.Canais.Where(c => c.NumeroWise == w.Numero)
                    .Select(c => new CanalMedicaoRequest(c.Canal, c.Multiplicador, c.NumeroWise)).ToList())).ToList());
    }

    // ── Coletas em andamento ────────────────────────────────────────

    public async Task<IReadOnlyList<ColetaIotResumoDto>> ListarEmAndamentoAsync(
        Guid? maquinaLinhaId = null,
        CancellationToken cancellationToken = default)
    {
        var acompanhamentos = await _context.Acompanhamentos
            .AsNoTracking()
            .Where(a => a.FinalizadoEm == null && a.TipoColeta == TipoColeta.SemiAutomatico // só as de WISE
                        && (maquinaLinhaId == null || a.MaquinaLinhaId == maquinaLinhaId))
            .Select(a => new
            {
                a.Id,
                a.MaquinaLinhaId,
                a.MaquinaLinha.MaquinaId,
                Maquina = a.MaquinaLinha.Maquina.Nome,
                a.MaquinaLinha.LinhaId,
                Linha = a.MaquinaLinha.Linha.Nome,
                Cliente = a.MaquinaLinha.Linha.Cliente.Nome,
                a.MaquinaLinha.Ordem,
                a.UsuarioId,
                Usuario = a.Usuario.Nome,
                a.IniciadoEm,
                a.TempoDeteccaoParadaSegundos,
                a.EnderecoIpWise,
                Canais = a.Canais.OrderBy(c => c.NumeroWise).ThenBy(c => c.Canal).Select(c => new { c.Canal, c.Multiplicador, c.NumeroWise }).ToList(),
                Wises = a.Wises.OrderBy(w => w.Numero).Select(w => new { w.Numero, w.EnderecoIp, w.UltimaMensagemEm }).ToList()
            })
            .ToListAsync(cancellationToken);

        var resumos = new List<ColetaIotResumoDto>();
        foreach (var a in acompanhamentos.OrderBy(a => a.Cliente).ThenBy(a => a.Linha).ThenBy(a => a.Ordem))
        {
            var sessao = await _context.Sessoes
                .AsNoTracking()
                .Where(s => s.AcompanhamentoId == a.Id && s.Status == StatusSessao.EmAndamento)
                .Select(s => new { s.Id, s.Inicio, s.VelocidadeNominal })
                .FirstOrDefaultAsync(cancellationToken);

            var ultimaLeitura = sessao is null ? null : await _context.Producoes
                .AsNoTracking()
                .Where(p => p.SessaoId == sessao.Id)
                .OrderByDescending(p => p.Hora)
                .Select(p => new { p.Quantidade, p.Refugo, p.Hora })
                .FirstOrDefaultAsync(cancellationToken);

            var parada = sessao is null ? null : await _context.Paradas
                .AsNoTracking()
                .Where(p => p.SessaoId == sessao.Id && p.Fim == null)
                .OrderByDescending(p => p.Inicio)
                .Select(p => new { p.Id, p.Inicio, p.MotivoId, Motivo = p.Motivo == null ? null : p.Motivo.Nome, Tipo = p.Motivo == null ? (TipoParada?)null : p.Motivo.Tipo })
                .FirstOrDefaultAsync(cancellationToken);

            var naoClassificadas = sessao is null ? 0 : await _context.Paradas
                .CountAsync(p => p.SessaoId == sessao.Id && p.MotivoId == null, cancellationToken);

            var semComunicacaoDesde = await _context.PeriodosSemComunicacao
                .Where(p => p.MaquinaLinhaId == a.MaquinaLinhaId && p.Fim == null)
                .OrderBy(p => p.Inicio)
                .Select(p => (DateTime?)p.Inicio)
                .FirstOrDefaultAsync(cancellationToken);

            resumos.Add(new ColetaIotResumoDto(
                a.Id, a.MaquinaLinhaId, a.Maquina, a.LinhaId, a.Linha, a.Cliente,
                a.UsuarioId, a.Usuario, a.IniciadoEm, a.TempoDeteccaoParadaSegundos,
                a.Canais.Select(c => new CanalMedicaoRequest(c.Canal, c.Multiplicador, c.NumeroWise)).ToList(),
                a.EnderecoIpWise,
                sessao?.Id, sessao?.Inicio, sessao?.VelocidadeNominal ?? 0,
                ultimaLeitura?.Quantidade ?? 0, ultimaLeitura?.Refugo ?? 0, ultimaLeitura?.Hora,
                parada is null ? null : new ParadaAbertaDto(parada.Id, parada.Inicio, parada.MotivoId, parada.Motivo, parada.Tipo ?? TipoParada.Interna),
                semComunicacaoDesde,
                naoClassificadas,
                a.MaquinaId,
                a.Wises.Select(w => new WiseDaColetaDto(w.Numero, w.EnderecoIp, w.UltimaMensagemEm)).ToList()));
        }

        return resumos;
    }

    // ── Configuração ────────────────────────────────────────────────

    public async Task<ConfiguracaoColetaIot> CarregarConfiguracaoAsync(
        Guid acompanhamentoId,
        CancellationToken cancellationToken = default)
    {
        var acompanhamento = await _context.Acompanhamentos
            .Include(a => a.MaquinaLinha)
            .Include(a => a.Canais)
            .FirstOrDefaultAsync(a => a.Id == acompanhamentoId, cancellationToken)
            ?? throw new InvalidOperationException($"Acompanhamento {acompanhamentoId} não existe.");

        return await MontarConfiguracaoAsync(
            acompanhamento.MaquinaLinha,
            acompanhamento.Canais.Select(c => new CanalMedicao(c.Canal, c.Multiplicador, c.NumeroWise)),
            acompanhamento.TempoDeteccaoParadaSegundos,
            cancellationToken);
    }

    private async Task<ConfiguracaoColetaIot> MontarConfiguracaoAsync(
        MaquinaLinha maquinaLinha,
        IEnumerable<CanalMedicao> canais,
        int tempoDeteccaoParadaSegundos,
        CancellationToken cancellationToken)
    {
        var regras = await CarregarRegrasVigentesAsync(maquinaLinha, cancellationToken);
        return new ConfiguracaoColetaIot(
            canais,
            TimeSpan.FromSeconds(tempoDeteccaoParadaSegundos),
            _opcoes.TempoSemComunicacao,
            MapeadorRegras.ParaDominio(regras));
    }

    /// <summary>
    /// Customizadas da máquina da linha, se houver; senão, as do catálogo
    /// (criando o padrão na hora se a máquina ainda não tiver).
    /// </summary>
    private async Task<List<RegraClassificacao>> CarregarRegrasVigentesAsync(
        MaquinaLinha maquinaLinha,
        CancellationToken cancellationToken)
    {
        IQueryable<RegraClassificacao> Regras() => _context.RegrasClassificacao
            .Include(r => r.Condicoes)
            .Include(r => r.MotivoParada);

        if (await _context.ConjuntosRegras.AnyAsync(c => c.MaquinaLinhaId == maquinaLinha.Id, cancellationToken))
        {
            return await Regras()
                .Where(r => r.ConjuntoRegras.MaquinaLinhaId == maquinaLinha.Id)
                .ToListAsync(cancellationToken);
        }

        await _regrasPadrao.GarantirAsync(maquinaLinha.MaquinaId, cancellationToken);
        return await Regras()
            .Where(r => r.ConjuntoRegras.MaquinaId == maquinaLinha.MaquinaId)
            .ToListAsync(cancellationToken);
    }

    // ── Apoio ───────────────────────────────────────────────────────

    /// <summary>
    /// Sessão da coleta, com a leitura inicial de produção = o contador da máquina informado
    /// ao iniciar (0 se não informado): a produção do WISE soma a partir dela, e o OEE continua
    /// calculando última leitura menos a inicial, como no Manual.
    /// </summary>
    internal static Sessao NovaSessao(Acompanhamento acompanhamento, DateTime inicio, decimal velocidadeNominal, decimal sobreVelocidade, int producaoInicial = 0, string? computador = null)
    {
        var sessao = new Sessao
        {
            IniciadaNoComputador = string.IsNullOrWhiteSpace(computador) ? null : computador.Trim(),
            Id = Guid.NewGuid(),
            MaquinaLinhaId = acompanhamento.MaquinaLinhaId,
            UsuarioId = acompanhamento.UsuarioId,
            AcompanhamentoId = acompanhamento.Id,
            Inicio = inicio,
            Status = StatusSessao.EmAndamento,
            TipoColeta = TipoColeta.SemiAutomatico,
            VelocidadeNominal = velocidadeNominal,
            SobreVelocidade = sobreVelocidade,
            CriadoEm = inicio
        };
        sessao.Producoes.Add(new Producao { Id = Guid.NewGuid(), Quantidade = producaoInicial, Refugo = 0, Hora = inicio });
        return sessao;
    }
}
