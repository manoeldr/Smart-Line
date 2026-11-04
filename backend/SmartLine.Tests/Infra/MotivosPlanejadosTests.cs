using SmartLine.Core.Entities.Global;
using SmartLine.Core.Enums;
using SmartLine.Infrastructure.Repositories;

namespace SmartLine.Tests.Infra;

/// <summary>Motivos planejados: uma lista só para a instalação (Configurações → Geral), sem máquina dona.</summary>
public class MotivosPlanejadosTests : IDisposable
{
    private readonly CenarioColeta _c = new();

    public void Dispose() => _c.Dispose();

    private async Task<T> Com<T>(Func<MaquinaService, Task<T>> acao)
    {
        await using var db = _c.Banco.NovoContexto();
        return await acao(new MaquinaService(db));
    }

    [Fact]
    public async Task Criar_FicaSemMaquina_EAparecePraQualquerMaquina()
    {
        var criado = await Com(s => s.CriarMotivoParadaPlanejadoAsync("Almoço"));

        await using (var db = _c.Banco.NovoContexto())
        {
            var m = await db.MotivosParada.FindAsync(Guid.Parse(criado.Id));
            Assert.Null(m!.MaquinaId);
            Assert.Equal(TipoParada.Planejada, m.Tipo);
        }

        var daMaquina = await Com(s => s.GetMotivosParadaAsync(_c.MaquinaCatalogo));
        Assert.Contains(daMaquina, m => m.Id == criado.Id && m.Tipo == "Planejada"); // mesmo formato de id na lista e no criado
    }

    [Fact]
    public async Task CriarPelaTelaDeMedicao_ComTipoPlanejada_NaoViraInterna()
    {
        var criado = await Com(s => s.CriarMotivoParadaAsync(_c.MaquinaCatalogo, "Setup", "Planejada"));
        Assert.Equal("Planejada", criado.Tipo);
        Assert.Single(await Com(s => s.ListarPlanejadosAsync()));
    }

    [Fact]
    public async Task MesmoTexto_NaoDuplica()
    {
        var a = await Com(s => s.CriarMotivoParadaPlanejadoAsync("Troca de turno"));
        var b = await Com(s => s.CriarMotivoParadaPlanejadoAsync("  troca de TURNO "));
        Assert.Equal(a.Id, b.Id);
        Assert.Single(await Com(s => s.ListarPlanejadosAsync()));
    }

    [Fact]
    public async Task Renomear_ERemover()
    {
        var criado = await Com(s => s.CriarMotivoParadaPlanejadoAsync("Almoco"));

        var renomeado = await Com(s => s.RenomearPlanejadoAsync(Guid.Parse(criado.Id), "Almoço"));
        Assert.Equal("Almoço", renomeado!.Nome);

        Assert.True(await Com(s => s.DeletarMotivoParadaAsync(Guid.Parse(criado.Id))));
        Assert.Empty(await Com(s => s.ListarPlanejadosAsync()));
        // Removido = inativo, não apagado: as paradas antigas continuam apontando para ele
        await using var db = _c.Banco.NovoContexto();
        Assert.False((await db.MotivosParada.FindAsync(Guid.Parse(criado.Id)))!.Ativo);
        Assert.Null(await Com(s => s.RenomearPlanejadoAsync(Guid.Parse(criado.Id), "x")));
    }

    [Fact]
    public async Task Renomear_SoMexeEmPlanejado()
    {
        var interno = new MotivoParada { Id = Guid.NewGuid(), MaquinaId = _c.MaquinaCatalogo, Nome = "Falha", Tipo = TipoParada.Interna };
        await using (var db = _c.Banco.NovoContexto()) { db.MotivosParada.Add(interno); await db.SaveChangesAsync(); }

        Assert.Null(await Com(s => s.RenomearPlanejadoAsync(interno.Id, "Outro")));
        await Assert.ThrowsAsync<ArgumentException>(() => Com(s => s.CriarMotivoParadaPlanejadoAsync("   ")));
    }
}
