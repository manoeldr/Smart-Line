using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using SmartLine.Core.Entities.Tenant;
using SmartLine.Infrastructure.Repositories;
using SmartLine.Integracoes.Visao;
using SmartLine.Tests.Infra;

namespace SmartLine.Tests.Integracoes;

/// <summary>
/// O recebimento inteiro, do JSON ao banco (SQLite em memória com o esquema real), com o
/// equipamento VISAO-01 cadastrado e o relógio em 27/11/2026 15:05 UTC.
/// </summary>
public class ReceptorLeiturasVisaoTests : IDisposable
{
    private static readonly DateTimeOffset Agora = new(2026, 11, 27, 15, 5, 0, TimeSpan.Zero);
    private const string Id1 = "3f2c9a1e-7b4d-4c1a-9e2f-5d6a7b8c9d01";
    private const string Id2 = "3f2c9a1e-7b4d-4c1a-9e2f-5d6a7b8c9d02";

    private readonly BancoEmMemoria _banco = new();
    private readonly FakeTimeProvider _tempo = new(Agora);
    private readonly Guid _equipamento = Guid.NewGuid();

    public ReceptorLeiturasVisaoTests()
    {
        using var db = _banco.NovoContexto();
        db.EquipamentosVisao.Add(new EquipamentoVisao { Id = _equipamento, Codigo = "VISAO-01", CriadoEm = Agora.UtcDateTime });
        db.SaveChanges();
    }

    public void Dispose() => _banco.Dispose();

    private static string Leitura(string id, string equipamento = "VISAO-01", string horario = "2026-11-27T15:04:05Z", long emPe = 100, long tombadas = 3) =>
        $"{{'id':'{id}','equipamento':'{equipamento}','horario':'{horario}','contadores':{{'em_pe':{emPe},'tombadas':{tombadas}}}}}";

    /// <summary>Recebe como a API recebe: o lote lido do JSON (aspas simples, para caber numa linha).</summary>
    private async Task<ResultadoRecebimento> Receber(params string[] leituras)
    {
        var json = "{'leituras':[" + string.Join(",", leituras) + "]}";
        var lote = JsonSerializer.Deserialize<LoteLeiturasVisao>(json.Replace('\'', '"'), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return await Receber(lote);
    }

    private async Task<ResultadoRecebimento> Receber(LoteLeiturasVisao? lote)
    {
        await using var db = _banco.NovoContexto();
        var receptor = new ReceptorLeiturasVisao(new LeiturasVisaoService(db, _tempo), _tempo, NullLogger<ReceptorLeiturasVisao>.Instance);
        return await receptor.ReceberAsync(lote);
    }

    private List<LeituraVisao> Gravadas()
    {
        using var db = _banco.NovoContexto();
        return db.LeiturasVisao.AsNoTracking().OrderBy(l => l.Horario).ToList();
    }

    [Fact]
    public async Task LeituraBoa_EhGravadaComoChegou()
    {
        var r = await Receber(Leitura(Id1, horario: "2026-11-27T12:04:05-03:00", emPe: 184230, tombadas: 412));

        Assert.Equal(SituacaoRecebimento.Processado, r.Situacao);
        Assert.Equal((1, 0, 0), (r.Resposta!.Aceitas, r.Resposta.Repetidas, r.Resposta.Recusadas.Count));
        var gravada = Assert.Single(Gravadas());
        Assert.Equal(Guid.Parse(Id1), gravada.Id);
        Assert.Equal(_equipamento, gravada.EquipamentoVisaoId);
        Assert.Equal(new DateTime(2026, 11, 27, 15, 4, 5, DateTimeKind.Utc), gravada.Horario);
        Assert.Equal(Agora.UtcDateTime, gravada.RecebidaEm);
        Assert.Equal("{\"em_pe\":184230,\"tombadas\":412}", gravada.Contadores);
    }

    [Fact]
    public async Task LeituraRuim_NaoDerrubaAsOutrasDoLote()
    {
        var r = await Receber(
            Leitura(Id1),
            Leitura(Id2, equipamento: "VISAO-07"),
            Leitura("nao-e-uuid"));

        Assert.Equal((1, 0), (r.Resposta!.Aceitas, r.Resposta.Repetidas));
        Assert.Equal(2, r.Resposta.Recusadas.Count);
        Assert.Contains(r.Resposta.Recusadas, x => x.Id == "nao-e-uuid" && x.Motivo.Contains("UUID"));
        Assert.Contains(r.Resposta.Recusadas, x => x.Id == Id2 && x.Motivo == "Equipamento VISAO-07 não cadastrado");
        Assert.Single(Gravadas());
    }

    [Fact]
    public async Task ReenviarOMesmoLote_NaoDuplica()
    {
        await Receber(Leitura(Id1), Leitura(Id2, horario: "2026-11-27T15:04:10Z"));

        var r = await Receber(Leitura(Id1), Leitura(Id2, horario: "2026-11-27T15:04:10Z"));

        Assert.Equal((0, 2, 0), (r.Resposta!.Aceitas, r.Resposta.Repetidas, r.Resposta.Recusadas.Count));
        Assert.Equal(2, Gravadas().Count);
    }

    [Fact]
    public async Task MesmoIdDuasVezesNoLote_GravaUmaSo()
    {
        var r = await Receber(Leitura(Id1), Leitura(Id1));

        Assert.Equal((1, 1), (r.Resposta!.Aceitas, r.Resposta.Repetidas));
        Assert.Single(Gravadas());
    }

    [Fact]
    public async Task LeiturasForaDeOrdem_SaoTodasGravadas()
    {
        var r = await Receber(
            Leitura(Id2, horario: "2026-11-27T15:04:10Z"),
            Leitura(Id1, horario: "2026-11-27T15:04:05Z"));

        Assert.Equal(2, r.Resposta!.Aceitas);
        Assert.Equal(new[] { Guid.Parse(Id1), Guid.Parse(Id2) }, Gravadas().Select(l => l.Id));
    }

    [Fact]
    public async Task SemALista_OuListaVazia_CorpoInvalido()
    {
        Assert.Equal(SituacaoRecebimento.CorpoInvalido, (await Receber((LoteLeiturasVisao?)null)).Situacao);
        Assert.Equal(SituacaoRecebimento.CorpoInvalido, (await Receber(new LoteLeiturasVisao(null))).Situacao);
        Assert.Equal(SituacaoRecebimento.CorpoInvalido, (await Receber(new LoteLeiturasVisao([]))).Situacao);
        Assert.Empty(Gravadas());
    }

    [Fact]
    public async Task MaisDeQuinhentas_RecusaAChamadaInteira()
    {
        var leituras = Enumerable.Range(0, ContratoVisao.MaximoLeiturasPorLote + 1)
            .Select(_ => Leitura(Guid.NewGuid().ToString()))
            .ToArray();

        var r = await Receber(leituras);

        Assert.Equal(SituacaoRecebimento.LoteGrandeDemais, r.Situacao);
        Assert.Empty(Gravadas());
    }

    [Fact]
    public async Task QuinhentasDeUmaVez_Cabem()
    {
        var leituras = Enumerable.Range(0, ContratoVisao.MaximoLeiturasPorLote)
            .Select(_ => Leitura(Guid.NewGuid().ToString()))
            .ToArray();

        var r = await Receber(leituras);

        Assert.Equal(ContratoVisao.MaximoLeiturasPorLote, r.Resposta!.Aceitas);
        Assert.Equal(ContratoVisao.MaximoLeiturasPorLote, Gravadas().Count);
    }
}
