using Microsoft.EntityFrameworkCore;
using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Interfaces;
using SmartLine.Infrastructure.Data;

namespace SmartLine.Infrastructure.Repositories;

public class EquipamentosVisaoService : IEquipamentosVisaoService
{
    private readonly SmartLineDbContext _context;
    private readonly TimeProvider _tempo;

    public EquipamentosVisaoService(SmartLineDbContext context, TimeProvider tempo)
    {
        _context = context;
        _tempo = tempo;
    }

    public async Task<IReadOnlyList<EquipamentoVisaoDto>> ListarAsync(CancellationToken cancellationToken = default)
    {
        var ids = await _context.EquipamentosVisao
            .AsNoTracking()
            .OrderBy(e => e.Codigo)
            .Select(e => e.Id)
            .ToListAsync(cancellationToken);

        var lista = new List<EquipamentoVisaoDto>(ids.Count);
        foreach (var id in ids)
        {
            if (await DtoAsync(id, cancellationToken) is { } dto)
                lista.Add(dto);
        }
        return lista;
    }

    public async Task<ResultadoCadastro<EquipamentoVisaoDto>> AdicionarAsync(
        SalvarEquipamentoVisaoRequest request,
        CancellationToken cancellationToken = default)
    {
        var (dados, erro) = await ValidarAsync(null, request, cancellationToken);
        if (dados is null)
            return ResultadoCadastro<EquipamentoVisaoDto>.Falha(erro!);

        var equipamento = new EquipamentoVisao
        {
            Id = Guid.NewGuid(),
            Codigo = dados.Codigo,
            Nome = dados.Nome,
            LinhaId = dados.LinhaId,
            DepoisDaMaquinaLinhaId = dados.DepoisDaMaquinaLinhaId,
            EnderecoSistema = dados.EnderecoSistema,
            ChaveSistema = string.IsNullOrWhiteSpace(dados.ChaveSistema) ? null : dados.ChaveSistema,
            CriadoEm = _tempo.GetUtcNow().UtcDateTime
        };
        _context.EquipamentosVisao.Add(equipamento);
        if (!await SalvarAsync(cancellationToken))
            return ResultadoCadastro<EquipamentoVisaoDto>.Falha($"Já existe um equipamento cadastrado com o código {dados.Codigo}.");

        return ResultadoCadastro<EquipamentoVisaoDto>.Ok((await DtoAsync(equipamento.Id, cancellationToken))!);
    }

    public async Task<ResultadoCadastro<EquipamentoVisaoDto>> EditarAsync(
        Guid id,
        SalvarEquipamentoVisaoRequest request,
        CancellationToken cancellationToken = default)
    {
        var equipamento = await _context.EquipamentosVisao.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
        if (equipamento is null)
            return ResultadoCadastro<EquipamentoVisaoDto>.Inexistente();

        var (dados, erro) = await ValidarAsync(id, request, cancellationToken);
        if (dados is null)
            return ResultadoCadastro<EquipamentoVisaoDto>.Falha(erro!);

        equipamento.Codigo = dados.Codigo;
        equipamento.Nome = dados.Nome;
        equipamento.LinhaId = dados.LinhaId;
        equipamento.DepoisDaMaquinaLinhaId = dados.DepoisDaMaquinaLinhaId;
        equipamento.EnderecoSistema = dados.EnderecoSistema;
        // Chave: nula = fica a que está; vazia = remove; preenchida = troca.
        if (dados.ChaveSistema is not null)
            equipamento.ChaveSistema = dados.ChaveSistema.Length == 0 ? null : dados.ChaveSistema;

        if (!await SalvarAsync(cancellationToken))
            return ResultadoCadastro<EquipamentoVisaoDto>.Falha($"Já existe um equipamento cadastrado com o código {dados.Codigo}.");

        return ResultadoCadastro<EquipamentoVisaoDto>.Ok((await DtoAsync(id, cancellationToken))!);
    }

    public async Task<ResultadoCadastro<bool>> RemoverAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var equipamento = await _context.EquipamentosVisao.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
        if (equipamento is null)
            return ResultadoCadastro<bool>.Inexistente();

        _context.EquipamentosVisao.Remove(equipamento);
        await _context.SaveChangesAsync(cancellationToken);
        return ResultadoCadastro<bool>.Ok(true);
    }

    public async Task<AcessoSistemaVisao?> ObterAcessoAsync(Guid id, CancellationToken cancellationToken = default) =>
        await _context.EquipamentosVisao
            .AsNoTracking()
            .Where(e => e.Id == id)
            .Select(e => new AcessoSistemaVisao(e.Id, e.Codigo, e.EnderecoSistema, e.ChaveSistema))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<DateTime> RegistrarZeramentoAsync(Guid id, Guid usuarioId, CancellationToken cancellationToken = default)
    {
        var em = _tempo.GetUtcNow().UtcDateTime;
        _context.ZeramentosVisao.Add(new ZeramentoVisao
        {
            Id = Guid.NewGuid(),
            EquipamentoVisaoId = id,
            UsuarioId = usuarioId,
            Em = em
        });
        await _context.SaveChangesAsync(cancellationToken);
        return em;
    }

    // ── Apoio ───────────────────────────────────────────────────────

    /// <param name="ChaveSistema">Nula = não veio; vazia = veio em branco; senão, a chave sem espaços nas pontas.</param>
    private sealed record DadosValidados(string Codigo, string? Nome, Guid? LinhaId, Guid? DepoisDaMaquinaLinhaId, string? EnderecoSistema, string? ChaveSistema);

    private async Task<(DadosValidados? Dados, string? Erro)> ValidarAsync(
        Guid? id,
        SalvarEquipamentoVisaoRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Codigo))
            return (null, "Informe o código do equipamento.");

        var codigo = LimitesEquipamentoVisao.NormalizarCodigo(request.Codigo);
        if (codigo is null)
            return (null, $"Código inválido: \"{request.Codigo.Trim()}\". Use até {LimitesEquipamentoVisao.TamanhoMaximoCodigo} letras sem acento, números, hífen ou sublinhado (ex.: VISAO-01).");

        var nome = string.IsNullOrWhiteSpace(request.Nome) ? null : request.Nome.Trim();
        if (nome?.Length > LimitesEquipamentoVisao.TamanhoMaximoNome)
            return (null, $"O nome pode ter no máximo {LimitesEquipamentoVisao.TamanhoMaximoNome} caracteres.");

        string? endereco = null;
        if (!string.IsNullOrWhiteSpace(request.EnderecoSistema))
        {
            endereco = request.EnderecoSistema.Trim().TrimEnd('/');
            if (endereco.Length > LimitesEquipamentoVisao.TamanhoMaximoEndereco)
                return (null, $"O endereço pode ter no máximo {LimitesEquipamentoVisao.TamanhoMaximoEndereco} caracteres.");
            if (!Uri.TryCreate(endereco, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                return (null, $"Endereço inválido: \"{endereco}\". Use o formato http://192.168.10.50:8080.");
        }

        var chave = request.ChaveSistema?.Trim();
        if (chave?.Length > LimitesEquipamentoVisao.TamanhoMaximoChave)
            return (null, $"A chave pode ter no máximo {LimitesEquipamentoVisao.TamanhoMaximoChave} caracteres.");

        // Posição: a máquina de referência precisa ser da linha da câmera. Vindo só a máquina,
        // a linha é a dela.
        var linhaId = request.LinhaId;
        if (request.DepoisDaMaquinaLinhaId is { } maquinaLinhaId)
        {
            var linhaDaMaquina = await _context.MaquinasLinha
                .AsNoTracking()
                .Where(m => m.Id == maquinaLinhaId)
                .Select(m => (Guid?)m.LinhaId)
                .FirstOrDefaultAsync(cancellationToken);
            if (linhaDaMaquina is null)
                return (null, "A máquina escolhida não existe mais.");
            if (linhaId is not null && linhaId != linhaDaMaquina)
                return (null, "A máquina escolhida não é da linha escolhida.");
            linhaId = linhaDaMaquina;
        }
        else if (linhaId is { } linhaEscolhida
            && !await _context.Linhas.AsNoTracking().AnyAsync(l => l.Id == linhaEscolhida, cancellationToken))
        {
            return (null, "A linha escolhida não existe mais.");
        }

        var repetido = await _context.EquipamentosVisao
            .AsNoTracking()
            .AnyAsync(e => e.Codigo == codigo && e.Id != id, cancellationToken);
        if (repetido)
            return (null, $"Já existe um equipamento cadastrado com o código {codigo}.");

        return (new DadosValidados(codigo, nome, linhaId, request.DepoisDaMaquinaLinhaId, endereco, chave), null);
    }

    private async Task<EquipamentoVisaoDto?> DtoAsync(Guid id, CancellationToken cancellationToken)
    {
        var e = await _context.EquipamentosVisao
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new
            {
                x.Id,
                x.Codigo,
                x.Nome,
                x.LinhaId,
                Linha = x.Linha != null ? x.Linha.Nome : null,
                Cliente = x.Linha != null ? x.Linha.Cliente.Nome : null,
                x.DepoisDaMaquinaLinhaId,
                DepoisDaMaquina = x.DepoisDaMaquinaLinha != null ? x.DepoisDaMaquinaLinha.Maquina.Nome : null,
                x.EnderecoSistema,
                TemChaveSistema = x.ChaveSistema != null,
                x.CriadoEm
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (e is null)
            return null;

        // Pelo índice (equipamento, horário): não percorre as leituras.
        var ultima = await _context.LeiturasVisao
            .AsNoTracking()
            .Where(l => l.EquipamentoVisaoId == id)
            .OrderByDescending(l => l.Horario)
            .Select(l => new { l.Horario })
            .FirstOrDefaultAsync(cancellationToken);

        return new EquipamentoVisaoDto(
            e.Id, e.Codigo, e.Nome, e.LinhaId, e.Linha, e.Cliente, e.DepoisDaMaquinaLinhaId, e.DepoisDaMaquina,
            e.EnderecoSistema, e.TemChaveSistema, e.CriadoEm, ultima?.Horario);
    }

    /// <summary>Falso se o índice único do código recusou (outra estação cadastrou o mesmo código agora).</summary>
    private async Task<bool> SalvarAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            _context.ChangeTracker.Clear();
            return false;
        }
    }
}
