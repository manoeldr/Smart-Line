using Microsoft.EntityFrameworkCore;
using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Enums;
using SmartLine.Core.Interfaces;
using SmartLine.Infrastructure.Repositories;

namespace SmartLine.Tests.Infra;

/// <summary>
/// Estação que começou (ou finalizou) a medição sem servidor manda a hora real quando a fila
/// chega: o início e o fim gravados são esses, não a hora do reenvio. Hora no futuro (relógio
/// adiantado) cai em "agora", e o fim nunca fica antes do início.
/// </summary>
public class SessaoHoraInformadaTests : IDisposable
{
    private readonly BancoEmMemoria _banco = new();
    private readonly Guid _maquinaLinha = Guid.NewGuid();
    private readonly Guid _usuario = Guid.NewGuid();

    public SessaoHoraInformadaTests()
    {
        using var db = _banco.NovoContexto();
        var cliente = new Cliente { Id = Guid.NewGuid(), Nome = "Cliente" };
        var linha = new Linha { Id = Guid.NewGuid(), ClienteId = cliente.Id, Nome = "Linha 1" };
        var catalogo = new SmartLine.Core.Entities.Global.Maquina { Id = Guid.NewGuid(), Nome = "Enchedora", Ativo = true };
        db.AddRange(cliente, linha, catalogo,
            new MaquinaLinha { Id = _maquinaLinha, LinhaId = linha.Id, MaquinaId = catalogo.Id, VelocidadeNominal = 36000, Ativo = true },
            new Usuario { Id = _usuario, Nome = "Auditor", Login = "auditor", SenhaHash = "x", Nivel = NivelUsuario.Auditor, ClienteId = cliente.Id });
        db.SaveChanges();
    }

    public void Dispose() => _banco.Dispose();

    private static AbrirSessaoRequest Abrir(DateTime? inicio) => new(36000, 0, null, "Manual", [], inicio);

    [Fact]
    public async Task InicioInformado_FicaComoHoraRealDoInicio()
    {
        var inicioReal = DateTime.UtcNow.AddHours(-2);
        await using var db = _banco.NovoContexto();
        var sessao = await new SessaoService(db).AbrirAsync(_maquinaLinha, _usuario, Abrir(inicioReal), "PC-AUDITORIA");

        var gravada = await db.Sessoes.SingleAsync(s => s.Id == Guid.Parse(sessao!.Id));
        Assert.Equal(inicioReal, gravada.Inicio, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task InicioNoFuturoOuAusente_ViraAgora()
    {
        await using var db = _banco.NovoContexto();
        var servico = new SessaoService(db);
        var antes = DateTime.UtcNow;

        var noFuturo = await servico.AbrirAsync(_maquinaLinha, _usuario, Abrir(DateTime.UtcNow.AddHours(1)), null);
        var gravada = await db.Sessoes.SingleAsync(s => s.Id == Guid.Parse(noFuturo!.Id));
        Assert.InRange(gravada.Inicio, antes, DateTime.UtcNow.AddSeconds(1));
    }

    [Fact]
    public async Task FimInformado_FicaComoHoraRealDoFim_ENuncaAntesDoInicio()
    {
        var inicioReal = DateTime.UtcNow.AddHours(-3);
        var fimReal = DateTime.UtcNow.AddHours(-1);
        await using var db = _banco.NovoContexto();
        var servico = new SessaoService(db);
        var sessao = await servico.AbrirAsync(_maquinaLinha, _usuario, Abrir(inicioReal), null);
        var id = Guid.Parse(sessao!.Id);

        Assert.True(await servico.FinalizarComLeituraAsync(id, new FinalizarSessaoRequest(1000, 0, [], fimReal)));

        await using var confere = _banco.NovoContexto();
        var gravada = await confere.Sessoes.Include(s => s.Producoes).SingleAsync(s => s.Id == id);
        Assert.Equal(fimReal, gravada.Fim!.Value, TimeSpan.FromSeconds(1));
        Assert.Equal(fimReal, Assert.Single(gravada.Producoes).Hora, TimeSpan.FromSeconds(1));

        // Fim antes do início (relógio da estação errado): fica no início.
        var outra = await servico.AbrirAsync(_maquinaLinha, _usuario, Abrir(inicioReal), null);
        var outraId = Guid.Parse(outra!.Id);
        await servico.FinalizarComLeituraAsync(outraId, new FinalizarSessaoRequest(0, 0, [], inicioReal.AddHours(-1)));
        await using var confere2 = _banco.NovoContexto();
        Assert.Equal(inicioReal, (await confere2.Sessoes.SingleAsync(s => s.Id == outraId)).Fim!.Value, TimeSpan.FromSeconds(1));
    }
}
