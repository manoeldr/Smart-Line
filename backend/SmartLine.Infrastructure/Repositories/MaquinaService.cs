using Microsoft.EntityFrameworkCore;
using SmartLine.Core.Enums;
using SmartLine.Core.Interfaces;
using SmartLine.Infrastructure.Data;

namespace SmartLine.Infrastructure.Repositories;

public class MaquinaService : IMaquinaService
{
    private readonly SmartLineDbContext _context;

    public MaquinaService(SmartLineDbContext context)
    {
        _context = context;
    }

    public async Task<IList<MotivoParadaDto>> GetMotivosParadaAsync(Guid maquinaId)
    {
        // Motivos internos/externos: apenas da própria máquina
        // Dto montado em memória: o Guid convertido pelo banco sairia em maiúsculas e o criado
        // na hora em minúsculas, e a tela compara ids.
        var motivosProprios = (await _context.MotivosParada
            .Where(m => m.MaquinaId == maquinaId && m.Ativo && m.Tipo != TipoParada.Planejada)
            .OrderBy(m => m.Nome)
            .Select(m => new { m.Id, m.Nome, m.Tipo })
            .ToListAsync())
            .Select(m => new MotivoParadaDto(m.Id.ToString(), m.Nome, m.Tipo.ToString()))
            .ToList();

        // Motivos planejados: uma lista só para a instalação inteira (Configurações → Geral)
        var motivosPlanejados = await ListarPlanejadosAsync();

        return motivosProprios.Concat(motivosPlanejados).ToList();
    }

    public async Task<MotivoParadaDto> CriarMotivoParadaAsync(Guid maquinaId, string nome, string tipo)
    {
        // "Planejada" não é da máquina: vai para a lista da instalação (antes virava Interna por engano).
        if (string.Equals(tipo, "Planejada", StringComparison.OrdinalIgnoreCase))
            return await CriarMotivoParadaPlanejadoAsync(nome);

        var tipoEnum = string.Equals(tipo, "Externa", StringComparison.OrdinalIgnoreCase) ? TipoParada.Externa : TipoParada.Interna;
        var motivo = new SmartLine.Core.Entities.Global.MotivoParada
        {
            Id = Guid.NewGuid(),
            MaquinaId = maquinaId,
            Nome = LimitarNome(nome),
            Tipo = tipoEnum,
            Ativo = true,
        };
        _context.MotivosParada.Add(motivo);
        await _context.SaveChangesAsync();
        return new MotivoParadaDto(motivo.Id.ToString(), motivo.Nome, motivo.Tipo.ToString());
    }

    // Nome do motivo com até 28 caracteres: é o que cabe numa linha da linha do tempo do relatório
    private static string LimitarNome(string? nome)
    {
        var limpo = (nome ?? "").Trim();
        return limpo.Length > 28 ? limpo[..28].TrimEnd() : limpo;
    }

    public async Task<MotivoParadaDto> CriarMotivoParadaPlanejadoAsync(string nome)
    {
        var limpo = LimitarNome(nome);
        if (limpo.Length == 0)
            throw new ArgumentException("Informe o texto do motivo.", nameof(nome));

        // O mesmo texto já cadastrado e ativo: não duplica (quem cadastra pela tela de Medição não vê a lista toda).
        var existente = await _context.MotivosParada
            .FirstOrDefaultAsync(m => m.MaquinaId == null && m.Tipo == TipoParada.Planejada && m.Ativo && m.Nome.ToLower() == limpo.ToLower());
        if (existente is not null)
            return new MotivoParadaDto(existente.Id.ToString(), existente.Nome, existente.Tipo.ToString());

        var motivo = new SmartLine.Core.Entities.Global.MotivoParada
        {
            Id = Guid.NewGuid(),
            MaquinaId = null,
            Nome = limpo,
            Tipo = TipoParada.Planejada,
            Ativo = true,
        };
        _context.MotivosParada.Add(motivo);
        await _context.SaveChangesAsync();
        return new MotivoParadaDto(motivo.Id.ToString(), motivo.Nome, motivo.Tipo.ToString());
    }

    public async Task<IList<MotivoParadaDto>> ListarPlanejadosAsync() =>
        (await _context.MotivosParada
            .Where(m => m.MaquinaId == null && m.Tipo == TipoParada.Planejada && m.Ativo)
            .OrderBy(m => m.Nome)
            .Select(m => new { m.Id, m.Nome, m.Tipo })
            .ToListAsync())
            .Select(m => new MotivoParadaDto(m.Id.ToString(), m.Nome, m.Tipo.ToString()))
            .ToList();

    public async Task<MotivoParadaDto?> RenomearPlanejadoAsync(Guid motivoId, string nome)
    {
        var limpo = LimitarNome(nome);
        if (limpo.Length == 0)
            throw new ArgumentException("Informe o texto do motivo.", nameof(nome));

        var motivo = await _context.MotivosParada
            .FirstOrDefaultAsync(m => m.Id == motivoId && m.MaquinaId == null && m.Tipo == TipoParada.Planejada && m.Ativo);
        if (motivo is null) return null;

        motivo.Nome = limpo;
        await _context.SaveChangesAsync();
        return new MotivoParadaDto(motivo.Id.ToString(), motivo.Nome, motivo.Tipo.ToString());
    }

    public async Task<bool> DeletarMotivoParadaAsync(Guid motivoId)
    {
        var motivo = await _context.MotivosParada.FindAsync(motivoId);
        if (motivo is null) return false;

        motivo.Ativo = false;
        await _context.SaveChangesAsync();
        return true;
    }
}