using Microsoft.EntityFrameworkCore;
using SmartLine.Core.Coleta;
using SmartLine.Core.Entities.Global;
using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Enums;
using SmartLine.Core.Interfaces;
using SmartLine.Core.Iot;
using SmartLine.Core.Plc;
using SmartLine.Infrastructure.Data;

namespace SmartLine.Infrastructure.Repositories;

/// <inheritdoc cref="IAcompanhamentoPlcService"/>
public class AcompanhamentoPlcService : IAcompanhamentoPlcService
{
    private readonly SmartLineDbContext _context;
    private readonly TimeProvider _tempo;
    private readonly OpcoesColetaIot _opcoes;

    /// <param name="opcoes">Parâmetros globais da coleta (o tempo sem comunicação é o mesmo dos dois modos).</param>
    public AcompanhamentoPlcService(SmartLineDbContext context, TimeProvider tempo, OpcoesColetaIot opcoes)
    {
        _context = context;
        _tempo = tempo;
        _opcoes = opcoes;
    }

    // ── Iniciar ─────────────────────────────────────────────────────

    public async Task<ResultadoIniciarAcompanhamento> IniciarAsync(
        Guid usuarioId,
        IniciarAcompanhamentoPlcRequest request,
        CancellationToken cancellationToken = default)
    {
        var ml = await _context.MaquinasLinha
            .FirstOrDefaultAsync(x => x.Id == request.MaquinaLinhaId, cancellationToken);
        var cadastro = await _context.TabelasPlc
            .AsNoTracking()
            .Include(t => t.Linhas)
            .FirstOrDefaultAsync(t => t.Id == request.TabelaPlcId, cancellationToken);

        // Medição simulada: o "IP" é o nome do PLC no simulador (Desenvolvedor → Simulador de PLC).
        var ip = request.Simulado
            ? (string.IsNullOrWhiteSpace(request.Ip) ? "simulador" : request.Ip.Trim())
            : EnderecoRede.Normalizar(request.Ip);
        var cpu = string.IsNullOrWhiteSpace(request.Cpu) ? LimitesColetaPlc.Cpus[0] : request.Cpu.Trim();

        var erro = await ValidarAsync(ml, cadastro, request, ip, cpu, cancellationToken);
        if (erro is not null)
            return new ResultadoIniciarAcompanhamento(null, erro);

        // Só o que esta medição coleta: sem os campos extras não escolhidos. O DB é o da
        // tabela, salvo ajuste no pedido.
        var tabela = MapeadorTabelaPlc.ParaModelo(cadastro!).ParaMedicao(request.CamposOpcionais);
        var motivos = await GarantirMotivosAsync(ml!.MaquinaId, tabela, cancellationToken);
        var conexao = new ConexaoPlc(ip!, request.NumeroDb ?? tabela.NumeroDb, request.Rack, request.Slot, cpu, request.Porta, request.Simulado);
        var campos = await GarantirCamposAsync(ml.MaquinaId, tabela, cancellationToken);
        var gravada = ConfiguracaoPlcGravada.De(tabela, conexao, request.Multiplicador, motivos, campos);

        var agora = _tempo.GetUtcNow().UtcDateTime;
        var acompanhamento = new Acompanhamento
        {
            Id = Guid.NewGuid(),
            MaquinaLinhaId = ml.Id,
            UsuarioId = usuarioId,
            IniciadoEm = agora,
            TipoColeta = TipoColeta.Automatico,
            TempoDeteccaoParadaSegundos = request.TempoDeteccaoParadaSegundos,
            ConfiguracaoPlc = gravada.ParaJson()
        };
        _context.Acompanhamentos.Add(acompanhamento);

        // Mesma forma da sessão do Semi Automático (AcompanhamentoService.NovaSessao), repetida
        // aqui para não mexer naquele código: a leitura inicial é a "produção até então", e o
        // que o PLC contar soma a partir dela.
        var sessao = new Sessao
        {
            Id = Guid.NewGuid(),
            MaquinaLinhaId = ml.Id,
            UsuarioId = usuarioId,
            AcompanhamentoId = acompanhamento.Id,
            Inicio = agora,
            Status = StatusSessao.EmAndamento,
            TipoColeta = TipoColeta.Automatico,
            VelocidadeNominal = request.VelocidadeNominal ?? ml.VelocidadeNominal,
            SobreVelocidade = request.SobreVelocidade ?? ml.SobreVelocidade,
            IniciadaNoComputador = string.IsNullOrWhiteSpace(request.Computador) ? null : request.Computador.Trim(),
            CriadoEm = agora
        };
        sessao.Producoes.Add(new Producao
        {
            Id = Guid.NewGuid(),
            Quantidade = ml.MedeProducao ? request.ProducaoInicial ?? 0 : 0,
            Refugo = 0,
            Hora = agora
        });
        _context.Sessoes.Add(sessao);

        // Os campos extras da medição ficam marcados na sessão, como no Manual: é por eles que
        // o detalhe da sessão sabe quais campos mostrar.
        foreach (var campoId in campos.Values.Distinct())
            _context.SessoesCampo.Add(new SessaoCampo { Id = Guid.NewGuid(), SessaoId = sessao.Id, CampoMaquinaId = campoId });

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Índice único "um acompanhamento em andamento por máquina": outra estação iniciou
            // nesta máquina entre a validação e a gravação.
            _context.ChangeTracker.Clear();
            return new ResultadoIniciarAcompanhamento(null,
                "Outra estação iniciou uma medição nesta máquina agora há pouco. Atualize e tente de novo.");
        }

        return new ResultadoIniciarAcompanhamento(
            new AcompanhamentoIniciadoDto(acompanhamento.Id, ml.Id, sessao.Id), null);
    }

    private async Task<string?> ValidarAsync(
        MaquinaLinha? ml,
        TabelaPlcCadastro? cadastro,
        IniciarAcompanhamentoPlcRequest request,
        string? ip,
        string cpu,
        CancellationToken cancellationToken)
    {
        if (ml is null || !ml.Ativo)
            return "Máquina não encontrada ou inativa.";
        if (request.ProducaoInicial < 0)
            return "A produção até então não pode ser negativa.";

        if (cadastro is null)
            return "Escolha a tabela de PLC. O cadastro é em Configurações → Tabelas de PLC.";

        TabelaPlc tabela;
        try
        {
            tabela = MapeadorTabelaPlc.ParaModelo(cadastro);
        }
        catch (ArgumentException ex)
        {
            return $"A tabela \"{cadastro.Nome}\" está inconsistente: {ex.Message}";
        }

        var semUso = tabela.LinhasSemUso;
        if (semUso.Count > 0)
        {
            return $"A tabela \"{tabela.Nome}\" ainda tem linhas sem \"usar como\": " +
                   $"{string.Join(", ", semUso.Select(l => l.Texto))}. " +
                   "Defina em Configurações → Tabelas de PLC antes de iniciar.";
        }

        if (ml.MedeProducao && !tabela.Le(UsoPlc.Producao))
            return $"Esta máquina mede produção, mas a tabela \"{tabela.Nome}\" não tem uma linha usada como Produção.";

        try
        {
            tabela.ParaMedicao(request.CamposOpcionais);
        }
        catch (ArgumentException ex)
        {
            return ex.ParamName is null ? ex.Message : ex.Message.Replace($" (Parameter '{ex.ParamName}')", "");
        }

        if (!request.Simulado)
        {
            if (string.IsNullOrWhiteSpace(request.Ip))
                return "Informe o IP do PLC.";
            if (ip is null)
                return $"IP do PLC inválido: \"{request.Ip.Trim()}\". Use o formato 192.168.10.50.";
        }

        if (request.NumeroDb is < 1)
            return "Informe o número do DB (1 ou mais).";
        if (request.Multiplicador < 1)
            return "O multiplicador precisa ser 1 ou mais.";
        if (request.TempoDeteccaoParadaSegundos is < 0 or > LimitesColetaPlc.TempoDeteccaoParadaMaximo)
            return $"O tempo de detecção de parada (Z) vai de 0 a {LimitesColetaPlc.TempoDeteccaoParadaMaximo} segundos.";
        if (request.Rack < 0 || request.Slot < 0)
            return "Rack e slot não podem ser negativos.";
        if (request.Porta is < 1 or > 65535)
            return "Porta do PLC inválida.";
        if (!LimitesColetaPlc.Cpus.Contains(cpu))
            return $"Modelo de CPU não reconhecido: \"{cpu}\".";

        // Só esta máquina: as outras da linha continuam livres (Manual, IoT ou Automático).
        var ocupada =
            await _context.Acompanhamentos.AnyAsync(a => a.FinalizadoEm == null && a.MaquinaLinhaId == ml.Id, cancellationToken)
            || await _context.Sessoes.AnyAsync(s => s.Status == StatusSessao.EmAndamento && s.MaquinaLinhaId == ml.Id, cancellationToken);
        return ocupada ? "Já existe uma medição em andamento nesta máquina." : null;
    }

    /// <summary>
    /// Motivo de parada para cada linha de parada da tabela, pelo texto. Parada sem motivo
    /// contaria como Interna, então toda linha de parada precisa do seu. Reaproveita o motivo de mesmo nome e tipo
    /// (sem diferenciar maiúsculas); cria o que faltar. Interno e externo são da máquina do
    /// catálogo; o programado é da instalação inteira (sem máquina), como no resto do sistema.
    /// </summary>
    private async Task<Dictionary<string, Guid>> GarantirMotivosAsync(Guid maquinaId, TabelaPlc tabela, CancellationToken cancellationToken)
    {
        var existentes = await _context.MotivosParada
            .Where(m => m.MaquinaId == maquinaId || (m.MaquinaId == null && m.Tipo == TipoParada.Planejada))
            .ToListAsync(cancellationToken);

        var porLinha = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var linha in tabela.Linhas)
        {
            if (linha.TipoParada is not { } tipo)
                continue; // só as linhas de parada têm motivo

            Guid? dono = tipo == TipoParada.Planejada ? null : maquinaId;
            var motivo = existentes.FirstOrDefault(m =>
                m.MaquinaId == dono && m.Tipo == tipo
                && string.Equals(m.Nome.Trim(), linha.Texto, StringComparison.CurrentCultureIgnoreCase));

            if (motivo is null)
            {
                motivo = new MotivoParada { Id = Guid.NewGuid(), MaquinaId = dono, Nome = linha.Texto, Tipo = tipo, Ativo = true };
                _context.MotivosParada.Add(motivo);
                existentes.Add(motivo);
            }

            porLinha[linha.Texto] = motivo.Id;
        }

        return porLinha;
    }

    /// <summary>
    /// Campo de coleta da máquina para cada linha "só mostrar" da tabela, pelo texto. São os
    /// mesmos campos extras do Manual (Configurações → Máquina): reaproveita o de mesmo nome
    /// (sem diferenciar maiúsculas) e cria o que faltar, no fim da lista.
    /// </summary>
    private async Task<Dictionary<string, Guid>> GarantirCamposAsync(Guid maquinaId, TabelaPlc tabela, CancellationToken cancellationToken)
    {
        var porLinha = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        var extras = tabela.Linhas.Where(l => l.Uso == UsoPlc.SoMostrar).ToList();
        if (extras.Count == 0)
            return porLinha;

        var existentes = await _context.CamposMaquina
            .Where(c => c.MaquinaId == maquinaId)
            .ToListAsync(cancellationToken);
        var ordem = existentes.Count == 0 ? 0 : existentes.Max(c => c.Ordem);

        foreach (var linha in extras)
        {
            var campo = existentes.FirstOrDefault(c => string.Equals(c.Nome.Trim(), linha.Texto, StringComparison.CurrentCultureIgnoreCase));
            if (campo is null)
            {
                campo = new CampoMaquina { Id = Guid.NewGuid(), MaquinaId = maquinaId, Nome = linha.Texto, Ordem = ++ordem, Ativo = true };
                _context.CamposMaquina.Add(campo);
                existentes.Add(campo);
            }

            porLinha[linha.Texto] = campo.Id;
        }

        return porLinha;
    }

    // ── Para o coletor ──────────────────────────────────────────────

    public async Task<IReadOnlyList<Guid>> ListarEmAndamentoAsync(CancellationToken cancellationToken = default) =>
        await _context.Acompanhamentos
            .AsNoTracking()
            .Where(a => a.FinalizadoEm == null && a.TipoColeta == TipoColeta.Automatico)
            .OrderBy(a => a.IniciadoEm)
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);

    public async Task<ColetaPlcCarregada> CarregarAsync(Guid acompanhamentoId, CancellationToken cancellationToken = default)
    {
        var a = await _context.Acompanhamentos
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == acompanhamentoId, cancellationToken)
            ?? throw new InvalidOperationException($"Acompanhamento {acompanhamentoId} não existe.");

        if (a.TipoColeta != TipoColeta.Automatico)
            throw new InvalidOperationException($"Acompanhamento {acompanhamentoId} não é uma medição pelo PLC.");

        var gravada = ConfiguracaoPlcGravada.DeJson(a.ConfiguracaoPlc);

        ConfiguracaoColetaPlc configuracao;
        try
        {
            configuracao = gravada.ParaColeta(TimeSpan.FromSeconds(a.TempoDeteccaoParadaSegundos), _opcoes.TempoSemComunicacao);
        }
        catch (ArgumentException ex)
        {
            throw new InvalidOperationException($"A configuração do PLC guardada está inconsistente: {ex.Message}", ex);
        }

        return new ColetaPlcCarregada(
            a.Id, a.MaquinaLinhaId, a.IniciadoEm, gravada.Conexao, configuracao,
            a.UltimoContadorProducaoPlc, a.UltimoContadorRefugoPlc);
    }

    // ── Última configuração ─────────────────────────────────────────

    public async Task<UltimaConfiguracaoPlcDto?> UltimaConfiguracaoAsync(Guid maquinaLinhaId, CancellationToken cancellationToken = default)
    {
        var ultimo = await _context.Acompanhamentos
            .AsNoTracking()
            .Where(a => a.MaquinaLinhaId == maquinaLinhaId && a.TipoColeta == TipoColeta.Automatico)
            .OrderByDescending(a => a.IniciadoEm)
            .Select(a => new { a.IniciadoEm, a.ConfiguracaoPlc, a.TempoDeteccaoParadaSegundos })
            .FirstOrDefaultAsync(cancellationToken);
        if (ultimo is null)
            return null;

        ConfiguracaoPlcGravada gravada;
        try
        {
            gravada = ConfiguracaoPlcGravada.DeJson(ultimo.ConfiguracaoPlc);
        }
        catch (InvalidOperationException)
        {
            return null; // sem o que sugerir: a tela abre em branco
        }

        var tabelaId = await _context.TabelasPlc
            .Where(t => t.Nome == gravada.NomeTabela)
            .Select(t => (Guid?)t.Id)
            .FirstOrDefaultAsync(cancellationToken);

        // Na cópia só ficam as linhas coletadas: as não obrigatórias que estão lá foram escolhidas.
        var opcionais = gravada.Linhas
            .Where(l => !l.Obrigatorio && l.Uso == UsoPlc.SoMostrar)
            .Select(l => l.Texto)
            .ToList();

        return new UltimaConfiguracaoPlcDto(
            ultimo.IniciadoEm, gravada.NomeTabela, tabelaId, gravada.Conexao, gravada.Multiplicador,
            ultimo.TempoDeteccaoParadaSegundos, opcionais);
    }
}
