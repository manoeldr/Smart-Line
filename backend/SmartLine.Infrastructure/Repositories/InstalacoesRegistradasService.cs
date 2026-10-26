using Microsoft.EntityFrameworkCore;
using SmartLine.Core.Entities.Global;
using SmartLine.Core.Interfaces;
using SmartLine.Core.Licenciamento;
using SmartLine.Infrastructure.Data;

namespace SmartLine.Infrastructure.Repositories;

/// <inheritdoc cref="IInstalacoesRegistradasService"/>
public class InstalacoesRegistradasService : IInstalacoesRegistradasService
{
    private readonly SmartLineDbContext _context;
    private readonly ILicencaService _licenca;

    public InstalacoesRegistradasService(SmartLineDbContext context, ILicencaService licenca)
    {
        _context = context;
        _licenca = licenca;
    }

    public async Task<IList<InstalacaoRegistradaDto>> ListarAsync(CancellationToken cancellationToken = default)
    {
        var instalacoes = await _context.InstalacoesRegistradas
            .OrderBy(i => i.Identificacao)
            .ToListAsync(cancellationToken);

        return [.. instalacoes.Select(Montar)];
    }

    public async Task<InstalacaoRegistradaDto> SalvarAsync(SalvarInstalacaoRequest req, CancellationToken cancellationToken = default)
    {
        var mac = MacAddress.Normalizar(req.MacAddress);
        if (mac.Length != 12) throw new MacInvalidoException();

        var identificacao = (req.Identificacao ?? "").Trim();
        if (identificacao.Length == 0) identificacao = MacAddress.Formatar(mac);

        var id = Guid.TryParse(req.Id, out var informado) ? informado : (Guid?)null;

        // O mesmo computador registrado duas vezes só gera confusão na hora do atendimento.
        var jaRegistrado = await _context.InstalacoesRegistradas
            .FirstOrDefaultAsync(i => i.MacAddress == mac && i.Id != id, cancellationToken);
        if (jaRegistrado is not null) throw new MacJaRegistradoException(jaRegistrado.Identificacao);

        var instalacao = id is { } existente
            ? await _context.InstalacoesRegistradas.FirstOrDefaultAsync(i => i.Id == existente, cancellationToken)
              ?? throw new KeyNotFoundException("Instalação não encontrada.")
            : new InstalacaoRegistrada { Id = Guid.NewGuid(), CriadoEm = DateTime.UtcNow };

        instalacao.Identificacao = identificacao;
        instalacao.MacAddress = mac;
        instalacao.Observacoes = string.IsNullOrWhiteSpace(req.Observacoes) ? null : req.Observacoes.Trim();

        if (id is null) _context.InstalacoesRegistradas.Add(instalacao);
        await _context.SaveChangesAsync(cancellationToken);

        return Montar(instalacao);
    }

    public async Task RemoverAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var instalacao = await _context.InstalacoesRegistradas.FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
        if (instalacao is null) return;

        _context.InstalacoesRegistradas.Remove(instalacao);
        await _context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Chave e senha saem derivadas do MAC na hora — não existem guardadas.</summary>
    private InstalacaoRegistradaDto Montar(InstalacaoRegistrada i) => new(
        Id: i.Id.ToString(),
        Identificacao: i.Identificacao,
        MacAddress: i.MacAddress,
        Observacoes: i.Observacoes,
        Chave: _licenca.GerarChaveEsperada(i.MacAddress),
        SenhaDesenvolvedor: _licenca.GerarSenhaDesenvolvedor(i.MacAddress),
        CriadoEm: i.CriadoEm);
}
