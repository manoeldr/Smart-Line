using Microsoft.Extensions.Time.Testing;
using SmartLine.Core.Interfaces;
using SmartLine.Infrastructure.Repositories;

namespace SmartLine.Tests.Infra;

public class ChavesApiServiceTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 27, 15, 0, 0, TimeSpan.Zero);
    private const string HashA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    private readonly BancoEmMemoria _banco = new();
    private readonly FakeTimeProvider _tempo = new(T0);

    public void Dispose() => _banco.Dispose();

    private async Task<T> Com<T>(Func<ChavesApiService, Task<T>> acao)
    {
        await using var db = _banco.NovoContexto();
        return await acao(new ChavesApiService(db, _tempo));
    }

    [Fact]
    public async Task Registrar_GuardaNomeLimpoHashEFinal_EAChavePassaAValer()
    {
        var r = await Com(s => s.RegistrarAsync("  Sistema de visão  ", HashA, "cdef"));

        Assert.True(r.Sucesso, r.Erro);
        Assert.Equal(("Sistema de visão", "cdef", T0.UtcDateTime), (r.Valor!.Nome, r.Valor.Final, r.Valor.CriadaEm));
        Assert.Null(r.Valor.RevogadaEm);
        Assert.True(await Com(s => s.EstaAtivaAsync(HashA)));
        Assert.False(await Com(s => s.EstaAtivaAsync(new string('b', 64))));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task Registrar_SemNome_Recusa(string? nome)
    {
        var r = await Com(s => s.RegistrarAsync(nome, HashA, "cdef"));

        Assert.Contains("Informe", r.Erro);
        Assert.Empty(await Com(s => s.ListarAsync()));
    }

    [Fact]
    public async Task Registrar_NomeLongoDemais_Recusa()
    {
        var r = await Com(s => s.RegistrarAsync(new string('x', LimitesChaveApi.TamanhoMaximoNome + 1), HashA, "cdef"));

        Assert.Contains("no máximo", r.Erro);
    }

    [Fact]
    public async Task Revogar_AChaveParaDeValer_EContinuaNaLista()
    {
        var id = (await Com(s => s.RegistrarAsync("Visão", HashA, "cdef"))).Valor!.Id;
        _tempo.Advance(TimeSpan.FromHours(1));

        var r = await Com(s => s.RevogarAsync(id));
        var deNovo = await Com(s => s.RevogarAsync(id));

        Assert.True(r.Sucesso);
        Assert.True(deNovo.Sucesso);
        Assert.False(await Com(s => s.EstaAtivaAsync(HashA)));
        var chave = Assert.Single(await Com(s => s.ListarAsync()));
        Assert.Equal(T0.UtcDateTime.AddHours(1), chave.RevogadaEm);
    }

    [Fact]
    public async Task Revogar_ChaveQueNaoExiste_NaoEncontrado()
    {
        var r = await Com(s => s.RevogarAsync(Guid.NewGuid()));

        Assert.True(r.NaoEncontrado);
    }

    [Fact]
    public async Task UltimoUso_EhMarcado_MasNoMaximoUmaVezPorMinuto()
    {
        await Com(s => s.RegistrarAsync("Visão", HashA, "cdef"));

        _tempo.Advance(TimeSpan.FromSeconds(10));
        await Com(s => s.EstaAtivaAsync(HashA));                 // primeira chamada: marca
        var primeiro = T0.UtcDateTime.AddSeconds(10);
        _tempo.Advance(TimeSpan.FromSeconds(30));
        await Com(s => s.EstaAtivaAsync(HashA));                 // 30 s depois: não regrava
        Assert.Equal(primeiro, (await Com(s => s.ListarAsync())).Single().UltimoUsoEm);

        _tempo.Advance(TimeSpan.FromSeconds(30));
        await Com(s => s.EstaAtivaAsync(HashA));                 // 60 s depois: regrava
        Assert.Equal(primeiro.AddSeconds(60), (await Com(s => s.ListarAsync())).Single().UltimoUsoEm);
    }

    [Fact]
    public async Task Listar_DaMaisNovaParaAMaisAntiga()
    {
        await Com(s => s.RegistrarAsync("Primeira", HashA, "aaaa"));
        _tempo.Advance(TimeSpan.FromMinutes(1));
        await Com(s => s.RegistrarAsync("Segunda", new string('b', 64), "bbbb"));

        var lista = await Com(s => s.ListarAsync());

        Assert.Equal(new[] { "Segunda", "Primeira" }, lista.Select(c => c.Nome));
    }
}
