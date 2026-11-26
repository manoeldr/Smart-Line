using Microsoft.EntityFrameworkCore;
using SmartLine.Core.Entities.Global;
using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Enums;
using SmartLine.Core.Interfaces;
using SmartLine.Core.Iot;
using SmartLine.Infrastructure.Data;

namespace SmartLine.Infrastructure.Repositories;

public class ConfiguracaoService : IConfiguracaoService
{
    private readonly SmartLineDbContext _context;
    private readonly IRegrasPadraoService _regrasPadrao;

    public ConfiguracaoService(SmartLineDbContext context, IRegrasPadraoService regrasPadrao)
    {
        _context = context;
        _regrasPadrao = regrasPadrao;
    }

    // ── Usuários ──────────────────────────────────────────────

    /// <summary>
    /// Cliente do usuário, conferido pelo nível: Auditor e Cliente só existem dentro de um
    /// cliente (é dele que saem as linhas que eles enxergam); Administrador e Desenvolvedor
    /// podem ficar sem, porque atendem todos.
    /// </summary>
    private async Task<Guid?> ClienteDoUsuarioAsync(NivelUsuario nivel, string? clienteId)
    {
        var id = Guid.TryParse(clienteId, out var informado) ? informado : (Guid?)null;
        var precisaDeCliente = nivel is NivelUsuario.Auditor or NivelUsuario.Cliente;

        if (id is null)
        {
            if (precisaDeCliente) throw new ClienteObrigatorioException(nivel.ToString());
            return null;
        }

        if (!await _context.Clientes.AnyAsync(c => c.Id == id))
            throw new ClienteObrigatorioException(nivel.ToString());

        return id;
    }
    public async Task<IList<UsuarioConfDto>> GetUsuariosAsync(bool chamadorDesenvolvedor, Guid? somenteUsuario = null) =>
        await _context.Usuarios
            .Include(u => u.Cliente)
            // O Administrador nem vê os Desenvolvedores — e, desde 23/11, só vê a própria conta.
            .Where(u => chamadorDesenvolvedor || u.Nivel != NivelUsuario.Desenvolvedor)
            .Where(u => somenteUsuario == null || u.Id == somenteUsuario)
            .OrderBy(u => u.Nome)
            .Select(u => new UsuarioConfDto(
                u.Id.ToString(), u.Nome, u.Login,
                u.Nivel.ToString(), u.Ativo,
                u.ClienteId != null ? u.ClienteId.ToString() : null,
                u.Cliente != null ? u.Cliente.Nome : null,
                u.Email
            ))
            .ToListAsync();

    public async Task<UsuarioConfDto> CriarUsuarioAsync(CriarUsuarioRequest req, bool chamadorDesenvolvedor)
    {
        var nivel = Enum.Parse<NivelUsuario>(req.Nivel);
        if (nivel == NivelUsuario.Desenvolvedor && !chamadorDesenvolvedor)
            throw new PerfilReservadoException();
        var usuario = new Usuario
        {
            Id = Guid.NewGuid(),
            Nome = req.Nome,
            Login = req.Login,
            // Desenvolvedor não tem senha no banco (entra com a senha derivada do segredo da licença).
            SenhaHash = nivel == NivelUsuario.Desenvolvedor ? "(senha derivada do segredo; não fica no banco)" : BCrypt.Net.BCrypt.HashPassword(req.Senha),
            Nivel = nivel,
            ClienteId = await ClienteDoUsuarioAsync(nivel, req.ClienteId),
            Email = LimparEmail(req.Email),
            Ativo = true,
        };
        _context.Usuarios.Add(usuario);
        await _context.SaveChangesAsync();
        return new UsuarioConfDto(
            usuario.Id.ToString(), usuario.Nome, usuario.Login,
            usuario.Nivel.ToString(), usuario.Ativo,
            usuario.ClienteId?.ToString(), null, usuario.Email
        );
    }

    public async Task<UsuarioConfDto> EditarUsuarioAsync(Guid id, EditarUsuarioRequest req, bool chamadorDesenvolvedor)
    {
        var usuario = await _context.Usuarios.FindAsync(id)
            ?? throw new Exception("Usuário não encontrado");
        var novoNivel = Enum.Parse<NivelUsuario>(req.Nivel);
        // Nem mexer num Desenvolvedor, nem promover alguém (inclusive a si mesmo) a Desenvolvedor.
        if (!chamadorDesenvolvedor && (usuario.Nivel == NivelUsuario.Desenvolvedor || novoNivel == NivelUsuario.Desenvolvedor))
            throw new PerfilReservadoException();
        // Confere o cliente antes de mexer no usuário: recusa não pode deixar metade alterada.
        var cliente = await ClienteDoUsuarioAsync(novoNivel, req.ClienteId);

        usuario.Nome = req.Nome;
        usuario.Login = req.Login;
        usuario.Nivel = novoNivel;
        usuario.Ativo = req.Ativo;
        usuario.ClienteId = cliente;
        usuario.Email = LimparEmail(req.Email);
        if (!string.IsNullOrWhiteSpace(req.Senha) && novoNivel != NivelUsuario.Desenvolvedor)
            usuario.SenhaHash = BCrypt.Net.BCrypt.HashPassword(req.Senha);
        await _context.SaveChangesAsync();
        return new UsuarioConfDto(
            usuario.Id.ToString(), usuario.Nome, usuario.Login,
            usuario.Nivel.ToString(), usuario.Ativo,
            usuario.ClienteId?.ToString(), null, usuario.Email
        );
    }

    public async Task<UsuarioConfDto> EditarPropriaContaAsync(Guid id, EditarUsuarioRequest req)
    {
        var usuario = await _context.Usuarios.Include(u => u.Cliente).FirstOrDefaultAsync(u => u.Id == id)
            ?? throw new Exception("Usuário não encontrado");
        if (usuario.Nivel == NivelUsuario.Desenvolvedor)
            throw new PerfilReservadoException();

        // Só o que é da pessoa: nível, cliente e ativo quem muda é o Desenvolvedor.
        usuario.Nome = req.Nome;
        usuario.Login = req.Login;
        usuario.Email = LimparEmail(req.Email);
        if (!string.IsNullOrWhiteSpace(req.Senha))
            usuario.SenhaHash = BCrypt.Net.BCrypt.HashPassword(req.Senha);
        await _context.SaveChangesAsync();
        return new UsuarioConfDto(
            usuario.Id.ToString(), usuario.Nome, usuario.Login,
            usuario.Nivel.ToString(), usuario.Ativo,
            usuario.ClienteId?.ToString(), usuario.Cliente?.Nome, usuario.Email
        );
    }

    private static string? LimparEmail(string? email)
    {
        var limpo = email?.Trim();
        return string.IsNullOrEmpty(limpo) ? null : limpo;
    }

    public async Task DeletarUsuarioAsync(Guid id, bool chamadorDesenvolvedor)
    {
        var usuario = await _context.Usuarios.FindAsync(id)
            ?? throw new Exception("Usuário não encontrado");
        if (usuario.Nivel == NivelUsuario.Desenvolvedor && !chamadorDesenvolvedor)
            throw new PerfilReservadoException();
        usuario.Ativo = false;
        await _context.SaveChangesAsync();
    }

    // ── Clientes ──────────────────────────────────────────────
    public async Task<IList<ClienteConfDto>> GetClientesAsync() =>
        await _context.Clientes
            .OrderBy(c => c.Nome)
            .Select(c => new ClienteConfDto(c.Id.ToString(), c.Nome, c.Estado, c.Ativo))
            .ToListAsync();

    public async Task<ClienteConfDto> CriarClienteAsync(CriarClienteRequest req)
    {
        var cliente = new Cliente
        {
            Id = Guid.NewGuid(),
            Nome = req.Nome,
            Estado = req.Estado,
            Ativo = true
        };
        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();
        return new ClienteConfDto(cliente.Id.ToString(), cliente.Nome, cliente.Estado, cliente.Ativo);
    }

    public async Task<ClienteConfDto> EditarClienteAsync(Guid id, EditarClienteRequest req)
    {
        var cliente = await _context.Clientes.FindAsync(id)
            ?? throw new Exception("Cliente não encontrado");
        cliente.Nome = req.Nome;
        cliente.Estado = req.Estado;
        cliente.Ativo = req.Ativo;
        await _context.SaveChangesAsync();
        return new ClienteConfDto(cliente.Id.ToString(), cliente.Nome, cliente.Estado, cliente.Ativo);
    }

    public async Task DeletarClienteAsync(Guid id)
    {
        var cliente = await _context.Clientes.FindAsync(id)
            ?? throw new Exception("Cliente não encontrado");
        cliente.Ativo = false;
        await _context.SaveChangesAsync();
    }

    // ── Linhas ────────────────────────────────────────────────
    public async Task<IList<LinhaConfDto>> GetLinhasAsync() =>
        await _context.Linhas
            .Include(l => l.Cliente)
            .OrderBy(l => l.Nome)
            .Select(l => new LinhaConfDto(
                l.Id.ToString(), l.Nome,
                l.ClienteId.ToString(), l.Cliente.Nome, l.Ativo,
                l.Maquinas.Count(m => m.Ativo)
            ))
            .ToListAsync();

    public async Task<LinhaConfDto> CriarLinhaAsync(CriarLinhaRequest req)
    {
        var linha = new Linha
        {
            Id = Guid.NewGuid(),
            Nome = req.Nome,
            ClienteId = Guid.Parse(req.ClienteId),
            Ativo = true
        };
        _context.Linhas.Add(linha);
        await _context.SaveChangesAsync();
        var cliente = await _context.Clientes.FindAsync(linha.ClienteId);
        return new LinhaConfDto(linha.Id.ToString(), linha.Nome, linha.ClienteId.ToString(), cliente?.Nome ?? "", linha.Ativo);
    }

    public async Task<LinhaConfDto> EditarLinhaAsync(Guid id, EditarLinhaRequest req)
    {
        var linha = await _context.Linhas.Include(l => l.Cliente).FirstOrDefaultAsync(l => l.Id == id)
            ?? throw new Exception("Linha não encontrada");
        linha.Nome = req.Nome;
        linha.Ativo = req.Ativo;
        await _context.SaveChangesAsync();
        return new LinhaConfDto(linha.Id.ToString(), linha.Nome, linha.ClienteId.ToString(), linha.Cliente.Nome, linha.Ativo);
    }

    public async Task DeletarLinhaAsync(Guid id)
    {
        var linha = await _context.Linhas.FindAsync(id)
            ?? throw new Exception("Linha não encontrada");
        linha.Ativo = false;
        await _context.SaveChangesAsync();
    }

    // ── Máquinas ──────────────────────────────────────────────
    public async Task<IList<MaquinaConfDto>> GetMaquinasAsync() =>
        await _context.Maquinas
            .OrderBy(m => m.Nome)
            .Select(m => new MaquinaConfDto(m.Id.ToString(), m.Nome, m.Fabricante, m.Descricao, m.Ativo, m.QuantidadeWise))
            .ToListAsync();

    public async Task<MaquinaConfDto> CriarMaquinaAsync(CriarMaquinaRequest req)
    {
        var (nome, sigla) = NomeESigla(req.Nome, req.Descricao);
        var maquina = new Maquina
        {
            Id = Guid.NewGuid(),
            Nome = nome,
            Fabricante = req.Fabricante,
            Descricao = sigla,
            Ativo = true
        };
        _context.Maquinas.Add(maquina);
        await _context.SaveChangesAsync();
        // Máquina nova já nasce com as regras padrão do Semi Automático (editáveis depois).
        await _regrasPadrao.GarantirAsync(maquina.Id);
        return new MaquinaConfDto(maquina.Id.ToString(), maquina.Nome, maquina.Fabricante, maquina.Descricao, maquina.Ativo, maquina.QuantidadeWise);
    }

    // Nome e sigla da máquina são obrigatórios (a sigla é o rótulo dos gráficos).
    private static (string Nome, string Sigla) NomeESigla(string? nome, string? sigla)
    {
        if (string.IsNullOrWhiteSpace(nome)) throw new ArgumentException("Informe o nome da máquina.");
        if (string.IsNullOrWhiteSpace(sigla)) throw new ArgumentException("Informe a sigla da máquina.");
        return (nome.Trim(), sigla.Trim());
    }

    public async Task<MaquinaConfDto> EditarMaquinaAsync(Guid id, EditarMaquinaRequest req)
    {
        var maquina = await _context.Maquinas.FindAsync(id)
            ?? throw new Exception("Máquina não encontrada");
        (maquina.Nome, maquina.Descricao) = NomeESigla(req.Nome, req.Descricao);
        maquina.Fabricante = req.Fabricante;
        maquina.Ativo = req.Ativo;
        await _context.SaveChangesAsync();
        return new MaquinaConfDto(maquina.Id.ToString(), maquina.Nome, maquina.Fabricante, maquina.Descricao, maquina.Ativo, maquina.QuantidadeWise);
    }

    public async Task<MaquinaConfDto> AtualizarQuantidadeWiseAsync(Guid id, int quantidade)
    {
        if (!EntradaWise.NumeroValido(quantidade))
            throw new ArgumentException($"A quantidade de WISE dedicados vai de 1 a {EntradaWise.Maximo}.");
        var maquina = await _context.Maquinas.FindAsync(id)
            ?? throw new Exception("Máquina não encontrada");
        maquina.QuantidadeWise = quantidade;
        await _context.SaveChangesAsync();
        return new MaquinaConfDto(maquina.Id.ToString(), maquina.Nome, maquina.Fabricante, maquina.Descricao, maquina.Ativo, maquina.QuantidadeWise);
    }

    public async Task DeletarMaquinaAsync(Guid id)
    {
        var maquina = await _context.Maquinas.FindAsync(id)
            ?? throw new Exception("Máquina não encontrada");
        maquina.Ativo = false;
        await _context.SaveChangesAsync();
    }

    // ── Campos de Máquina ─────────────────────────────────────
    public async Task<IList<CampoMaquinaDto>> GetCamposMaquinaAsync(Guid maquinaId) =>
        await _context.CamposMaquina
            .Where(c => c.MaquinaId == maquinaId)
            .OrderBy(c => c.Ordem)
            .Select(c => new CampoMaquinaDto(
                c.Id.ToString(), c.MaquinaId.ToString(),
                c.Nome, c.Unidade, c.Ordem, c.Ativo
            ))
            .ToListAsync();

    public async Task<CampoMaquinaDto> CriarCampoMaquinaAsync(Guid maquinaId, CriarCampoMaquinaRequest req)
    {
        var campo = new CampoMaquina
        {
            Id = Guid.NewGuid(),
            MaquinaId = maquinaId,
            Nome = req.Nome,
            Unidade = req.Unidade,
            Ordem = req.Ordem,
            Ativo = true
        };
        _context.CamposMaquina.Add(campo);
        await _context.SaveChangesAsync();
        return new CampoMaquinaDto(campo.Id.ToString(), campo.MaquinaId.ToString(), campo.Nome, campo.Unidade, campo.Ordem, campo.Ativo);
    }

    public async Task<CampoMaquinaDto> EditarCampoMaquinaAsync(Guid id, EditarCampoMaquinaRequest req)
    {
        var campo = await _context.CamposMaquina.FindAsync(id)
            ?? throw new Exception("Campo não encontrado");
        campo.Nome = req.Nome;
        campo.Unidade = req.Unidade;
        campo.Ordem = req.Ordem;
        campo.Ativo = req.Ativo;
        await _context.SaveChangesAsync();
        return new CampoMaquinaDto(campo.Id.ToString(), campo.MaquinaId.ToString(), campo.Nome, campo.Unidade, campo.Ordem, campo.Ativo);
    }

    public async Task DeletarCampoMaquinaAsync(Guid id)
    {
        var campo = await _context.CamposMaquina.FindAsync(id)
            ?? throw new Exception("Campo não encontrado");
        campo.Ativo = false;
        await _context.SaveChangesAsync();
    }
}