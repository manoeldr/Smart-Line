using Microsoft.EntityFrameworkCore;
using SmartLine.Core.Entities.Global;
using SmartLine.Core.Interfaces;
using SmartLine.Core.Plc;
using SmartLine.Infrastructure.Data;

namespace SmartLine.Infrastructure.Repositories;

/// <inheritdoc cref="ITabelasPlcService"/>
public class TabelasPlcService : ITabelasPlcService
{
    private readonly SmartLineDbContext _context;

    public TabelasPlcService(SmartLineDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<TabelaPlcDto>> ListarAsync(CancellationToken cancellationToken = default)
    {
        var tabelas = await _context.TabelasPlc
            .AsNoTracking()
            .Include(t => t.Dados)
            .Include(t => t.Status)
            .ToListAsync(cancellationToken);

        return tabelas
            .OrderBy(t => t.Nome, StringComparer.CurrentCultureIgnoreCase)
            .Select(ParaDto)
            .ToList();
    }

    public async Task<TabelaPlcDto?> ObterAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var tabela = await CarregarAsync(id, cancellationToken);
        return tabela is null ? null : ParaDto(tabela);
    }

    public async Task<TabelaPlcDto?> SalvarAsync(SalvarTabelaPlcRequest req, CancellationToken cancellationToken = default)
    {
        var modelo = Validar(req);
        await ExigirNomeLivreAsync(modelo.Nome, req.Id, cancellationToken);

        Guid id;
        if (req.Id is { } existente)
        {
            var cadastro = await _context.TabelasPlc.FirstOrDefaultAsync(t => t.Id == existente, cancellationToken);
            if (cadastro is null)
                return null;

            id = existente;

            // Substitui o conteúdo: as linhas antigas saem antes de as novas entrarem, senão
            // os índices únicos (dado e valor por tabela) acusariam repetição no meio da troca.
            await using var transacao = await _context.Database.BeginTransactionAsync(cancellationToken);
            await _context.TabelasPlcDados.Where(d => d.TabelaPlcId == id).ExecuteDeleteAsync(cancellationToken);
            await _context.TabelasPlcStatus.Where(s => s.TabelaPlcId == id).ExecuteDeleteAsync(cancellationToken);

            cadastro.Nome = modelo.Nome;
            cadastro.LeituraStatus = modelo.LeituraStatus;
            _context.TabelasPlcDados.AddRange(MapeadorTabelaPlc.Dados(modelo, id));
            _context.TabelasPlcStatus.AddRange(MapeadorTabelaPlc.Status(modelo, id));
            await _context.SaveChangesAsync(cancellationToken);
            await transacao.CommitAsync(cancellationToken);
        }
        else
        {
            id = await CriarAsync(modelo, cancellationToken);
        }

        _context.ChangeTracker.Clear();
        return await ObterAsync(id, cancellationToken);
    }

    public async Task<TabelaPlcDto?> CopiarAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var origem = await CarregarAsync(id, cancellationToken);
        if (origem is null)
            return null;

        var nomes = await _context.TabelasPlc.Select(t => t.Nome).ToListAsync(cancellationToken);
        var modelo = MapeadorTabelaPlc.ParaModelo(origem);
        var copia = new TabelaPlc(NomeDaCopia(origem.Nome, nomes), modelo.LeituraStatus, modelo.Pontos, modelo.Status);

        var novoId = await CriarAsync(copia, cancellationToken);
        _context.ChangeTracker.Clear();
        return await ObterAsync(novoId, cancellationToken);
    }

    public async Task<bool> ExcluirAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var cadastro = await _context.TabelasPlc.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (cadastro is null)
            return false;

        _context.TabelasPlc.Remove(cadastro); // as linhas vão junto (Cascade)
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> GarantirPadraoAsync(CancellationToken cancellationToken = default)
    {
        if (await _context.TabelasPlc.AnyAsync(cancellationToken))
            return false;

        await CriarAsync(TabelaPlcPadrao.SanmartinWeihenstephan(), cancellationToken);
        return true;
    }

    private async Task<Guid> CriarAsync(TabelaPlc modelo, CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid();
        _context.TabelasPlc.Add(new TabelaPlcCadastro
        {
            Id = id,
            Nome = modelo.Nome,
            LeituraStatus = modelo.LeituraStatus,
            Dados = MapeadorTabelaPlc.Dados(modelo, id),
            Status = MapeadorTabelaPlc.Status(modelo, id)
        });
        await _context.SaveChangesAsync(cancellationToken);
        return id;
    }

    private Task<TabelaPlcCadastro?> CarregarAsync(Guid id, CancellationToken cancellationToken) =>
        _context.TabelasPlc
            .AsNoTracking()
            .Include(t => t.Dados)
            .Include(t => t.Status)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    /// <summary>As regras da tabela são as do modelo puro: o que ele recusa vira mensagem para a tela.</summary>
    private static TabelaPlc Validar(SalvarTabelaPlcRequest req)
    {
        if ((req.Nome ?? "").Trim().Length > LimitesTabelaPlc.TamanhoMaximoNome)
            throw new TabelaPlcInvalidaException($"O nome da tabela passa de {LimitesTabelaPlc.TamanhoMaximoNome} caracteres.");

        try
        {
            return new TabelaPlc(
                req.Nome ?? "",
                req.LeituraStatus,
                (req.Dados ?? []).Select(d => new PontoPlc(d.Dado, d.Tipo, d.Endereco, d.Bit)),
                (req.Status ?? []).Select(s => new StatusPlc(s.Valor, s.Texto, s.ContaComo)));
        }
        catch (ArgumentException ex)
        {
            // A mensagem do .NET vem com " (Parameter 'x')" no fim: a tela mostra só o texto.
            var mensagem = ex.ParamName is null ? ex.Message : ex.Message.Replace($" (Parameter '{ex.ParamName}')", "");
            throw new TabelaPlcInvalidaException(mensagem);
        }
    }

    private async Task ExigirNomeLivreAsync(string nome, Guid? idAtual, CancellationToken cancellationToken)
    {
        var outras = await _context.TabelasPlc
            .Where(t => idAtual == null || t.Id != idAtual)
            .Select(t => t.Nome)
            .ToListAsync(cancellationToken);

        if (outras.Any(n => string.Equals(n, nome, StringComparison.CurrentCultureIgnoreCase)))
            throw new TabelaPlcInvalidaException($"Já existe uma tabela chamada \"{nome}\".");
    }

    /// <summary>"Nome (cópia)", ou "(cópia 2)", "(cópia 3)"… se já houver; corta o nome se passar do limite.</summary>
    private static string NomeDaCopia(string nome, IReadOnlyCollection<string> existentes)
    {
        for (var n = 1; ; n++)
        {
            var sufixo = n == 1 ? " (cópia)" : $" (cópia {n})";
            var baseNome = nome.Length + sufixo.Length > LimitesTabelaPlc.TamanhoMaximoNome
                ? nome[..(LimitesTabelaPlc.TamanhoMaximoNome - sufixo.Length)].TrimEnd()
                : nome;
            var candidato = baseNome + sufixo;

            if (!existentes.Any(e => string.Equals(e, candidato, StringComparison.CurrentCultureIgnoreCase)))
                return candidato;
        }
    }

    private static TabelaPlcDto ParaDto(TabelaPlcCadastro cadastro) => new(
        cadastro.Id,
        cadastro.Nome,
        cadastro.LeituraStatus,
        cadastro.Dados
            .OrderBy(d => d.Dado)
            .Select(d => new DadoTabelaPlcDto(d.Dado, d.Tipo, d.Endereco, d.Bit))
            .ToList(),
        cadastro.Status
            .OrderBy(s => s.Ordem)
            .Select(s => new StatusTabelaPlcDto(s.Valor, s.Texto, s.ContaComo))
            .ToList(),
        ProntaParaMedir: cadastro.Status.All(s => s.ContaComo is not null));
}
