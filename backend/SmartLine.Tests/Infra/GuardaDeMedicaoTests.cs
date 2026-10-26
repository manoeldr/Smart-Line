using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Enums;
using SmartLine.Core.Interfaces;
using SmartLine.Infrastructure.Repositories;

namespace SmartLine.Tests.Infra;

/// <summary>
/// A medição fica presa ao computador em que foi iniciada: o mesmo login aberto noutra estação
/// enxerga, mas não aponta. O servidor opera qualquer uma.
/// </summary>
public class GuardaDeMedicaoTests : IDisposable
{
    private readonly BancoEmMemoria _banco = new();
    private readonly Guid _sessao = Guid.NewGuid();
    private readonly Guid _parada = Guid.NewGuid();

    private static readonly OrigemDoPedido DaEstacaoQueIniciou = new("PC-AUDITORIA", false);
    private static readonly OrigemDoPedido DeOutraEstacao = new("PC-QUALIDADE", false);
    private static readonly OrigemDoPedido DoServidor = new("PC-SERVIDOR", true);
    private static readonly OrigemDoPedido DeUmNavegador = new(null, false);

    public GuardaDeMedicaoTests()
    {
        using var db = _banco.NovoContexto();
        var cliente = new Cliente { Id = Guid.NewGuid(), Nome = "Cliente" };
        var linha = new Linha { Id = Guid.NewGuid(), ClienteId = cliente.Id, Nome = "Linha 1" };
        var catalogo = new SmartLine.Core.Entities.Global.Maquina { Id = Guid.NewGuid(), Nome = "Enchedora", Ativo = true };
        var maquinaLinha = new MaquinaLinha { Id = Guid.NewGuid(), LinhaId = linha.Id, MaquinaId = catalogo.Id, VelocidadeNominal = 36000, Ativo = true };
        var usuario = new Usuario { Id = Guid.NewGuid(), Nome = "Auditor", Login = "auditor", SenhaHash = "x", Nivel = NivelUsuario.Auditor, ClienteId = cliente.Id };
        db.AddRange(cliente, linha, catalogo, maquinaLinha, usuario);
        db.Sessoes.Add(new Sessao
        {
            Id = _sessao, MaquinaLinhaId = maquinaLinha.Id, UsuarioId = usuario.Id,
            Inicio = DateTime.UtcNow, Status = StatusSessao.EmAndamento, VelocidadeNominal = 36000,
            IniciadaNoComputador = "PC-AUDITORIA",
            Paradas = { new Parada { Id = _parada, Inicio = DateTime.UtcNow } },
        });
        db.SaveChanges();
    }

    public void Dispose() => _banco.Dispose();

    private async Task Operar(OrigemDoPedido origem)
    {
        await using var db = _banco.NovoContexto();
        await new GuardaDeMedicao(db).GarantirPodeOperarAsync(_sessao, origem);
    }

    private async Task OperarPelaParada(OrigemDoPedido origem)
    {
        await using var db = _banco.NovoContexto();
        await new GuardaDeMedicao(db).GarantirPodeOperarPelaParadaAsync(_parada, origem);
    }

    [Fact]
    public async Task OComputadorQueIniciou_Opera() => await Operar(DaEstacaoQueIniciou);

    [Fact]
    public async Task OServidor_OperaQualquerUma() => await Operar(DoServidor);

    [Fact]
    public async Task OutraEstacao_NaoOpera_EAMensagemDizOnde()
    {
        var erro = await Assert.ThrowsAsync<MedicaoDeOutroComputadorException>(() => Operar(DeOutraEstacao));

        Assert.Contains("PC-AUDITORIA", erro.Message);
    }

    [Fact]
    public async Task NavegadorComumNoutraMaquina_NaoOpera() =>
        await Assert.ThrowsAsync<MedicaoDeOutroComputadorException>(() => Operar(DeUmNavegador));

    [Fact]
    public async Task PelaParada_SegueAMesmaRegra()
    {
        await OperarPelaParada(DaEstacaoQueIniciou);
        await Assert.ThrowsAsync<MedicaoDeOutroComputadorException>(() => OperarPelaParada(DeOutraEstacao));
    }

    [Fact]
    public async Task MedicaoAntigaSemComputadorGravado_ContinuaOperavelDeQualquerLugar()
    {
        using (var db = _banco.NovoContexto())
        {
            db.Sessoes.Single().IniciadaNoComputador = null;
            db.SaveChanges();
        }

        await Operar(DeOutraEstacao);
    }

    [Fact]
    public void NomeDoComputador_NaoDiferenciaMaiusculas() =>
        Assert.True(new OrigemDoPedido("pc-auditoria", false).PodeOperar("PC-AUDITORIA"));
}
