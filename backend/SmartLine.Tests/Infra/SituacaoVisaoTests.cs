using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Interfaces;
using SmartLine.Infrastructure.Repositories;
using static SmartLine.Tests.Infra.CenarioColeta;

namespace SmartLine.Tests.Infra;

/// <summary>
/// O que a tela mostra de cada câmera, e o registro de quem zerou. O cenário tem a Enchedora
/// (<see cref="CenarioColeta.MaquinaLinha"/>), o usuário "Auditor" e o relógio em T0.
/// </summary>
public class SituacaoVisaoTests : IDisposable
{
    private readonly CenarioColeta _c = new();

    public void Dispose() => _c.Dispose();

    private async Task<Guid> Equipamento(string codigo, Guid? depoisDaMaquina = null, string? endereco = null, string? chave = null, Guid? linha = null)
    {
        await using var db = _c.Banco.NovoContexto();
        var r = await new EquipamentosVisaoService(db, _c.Tempo)
            .AdicionarAsync(new SalvarEquipamentoVisaoRequest(codigo, null, linha, depoisDaMaquina, endereco, chave));
        Assert.True(r.Sucesso, r.Erro);
        return r.Valor!.Id;
    }

    private Guid Linha()
    {
        using var db = _c.Banco.NovoContexto();
        return db.MaquinasLinha.Single(m => m.Id == _c.MaquinaLinha).LinhaId;
    }

    private async Task Leitura(Guid equipamento, int horarioSegundos, int recebidaSegundos, long emPe, long tombadas)
    {
        await using var db = _c.Banco.NovoContexto();
        db.LeiturasVisao.Add(new LeituraVisao
        {
            Id = Guid.NewGuid(),
            EquipamentoVisaoId = equipamento,
            Horario = Em(horarioSegundos),
            RecebidaEm = Em(recebidaSegundos),
            Contadores = $"{{\"em_pe\":{emPe},\"tombadas\":{tombadas}}}"
        });
        await db.SaveChangesAsync();
    }

    private async Task<IReadOnlyList<SituacaoEquipamentoVisaoDto>> Situacao(Guid? linha = null)
    {
        await using var db = _c.Banco.NovoContexto();
        return await new LeiturasVisaoService(db, _c.Tempo).SituacaoAsync(linha);
    }

    [Fact]
    public async Task MostraOsContadoresDaLeituraMaisRecente_PeloHorarioDoSistemaDeVisao()
    {
        var id = await Equipamento("VISAO-01", _c.MaquinaLinha, "http://192.168.10.50:8080");
        // A mais nova chegou primeiro (fila reenviada fora de ordem): vale o horário de origem.
        await Leitura(id, horarioSegundos: 10, recebidaSegundos: 10, emPe: 200, tombadas: 4);
        await Leitura(id, horarioSegundos: 5, recebidaSegundos: 11, emPe: 100, tombadas: 2);
        _c.Tempo.Advance(TimeSpan.FromSeconds(12));

        var s = Assert.Single(await Situacao(Linha()));

        Assert.Equal(("VISAO-01", "Enchedora"), (s.Codigo, s.DepoisDaMaquina));
        Assert.Equal(Linha(), s.LinhaId);
        Assert.Equal(_c.MaquinaLinha, s.DepoisDaMaquinaLinhaId);
        Assert.Equal(200L, s.Contadores!["em_pe"]);
        Assert.Equal(4L, s.Contadores["tombadas"]);
        Assert.Equal(Em(10), s.UltimaLeituraEm);
        Assert.Equal(Em(10), s.RecebidaEm);
        Assert.False(s.SemComunicacao);
        Assert.True(s.TemCamera);
        Assert.Null(s.ZeradoEm);
    }

    [Fact]
    public async Task SemComunicacao_DepoisDeNoventaSegundosSemLeitura_OuSeNuncaEnviou()
    {
        var id = await Equipamento("VISAO-01");
        await Equipamento("VISAO-02");
        await Leitura(id, 0, 0, 10, 0);

        _c.Tempo.Advance(TimeSpan.FromSeconds(90));
        var noLimite = await Situacao();
        _c.Tempo.Advance(TimeSpan.FromSeconds(1));
        var depois = await Situacao();

        Assert.False(noLimite[0].SemComunicacao);
        Assert.True(depois[0].SemComunicacao);
        // Nunca enviou: sem contadores e sem comunicação desde o cadastro.
        Assert.Equal("VISAO-02", noLimite[1].Codigo);
        Assert.True(noLimite[1].SemComunicacao);
        Assert.Null(noLimite[1].Contadores);
        Assert.False(noLimite[1].TemCamera);
    }

    [Fact]
    public async Task PorLinha_SoAsCamerasDela_NaOrdemEmQueEstaoNaLinha()
    {
        // Depois da Enchedora há duas; a do início da linha (sem máquina antes) vem primeiro.
        await Equipamento("VISAO-03", _c.MaquinaLinha);
        await Equipamento("VISAO-02", _c.MaquinaLinha);
        await Equipamento("VISAO-09", linha: Linha());
        await Equipamento("VISAO-01");

        var daLinha = await Situacao(Linha());

        Assert.Equal(new[] { "VISAO-09", "VISAO-02", "VISAO-03" }, daLinha.Select(s => s.Codigo));
        Assert.Null(daLinha[0].DepoisDaMaquina);
        Assert.Equal(4, (await Situacao()).Count);
        Assert.Empty(await Situacao(Guid.NewGuid()));
    }

    [Fact]
    public async Task Estatisticas_ContamOQueAndouNoPeriodo_PorHora()
    {
        var id = await Equipamento("VISAO-01");
        await Leitura(id, -10, -10, emPe: 1000, tombadas: 10);    // antes do período: ponto de partida
        await Leitura(id, 60, 60, emPe: 1100, tombadas: 12);      // 11:01 → +100 / +2
        await Leitura(id, 3600, 3600, emPe: 1500, tombadas: 15);  // 12:00 → +400 / +3
        await Leitura(id, 3700, 3700, emPe: 20, tombadas: 1);     // zerado às 12:01 → +20 / +1
        await Leitura(id, 9000, 9000, emPe: 999, tombadas: 9);    // depois do período

        await using var db = _c.Banco.NovoContexto();
        var servico = new LeiturasVisaoService(db, _c.Tempo);
        var e = await servico.EstatisticasAsync(id, Em(0), Em(7200));

        Assert.NotNull(e);
        Assert.Equal(3, e.Leituras);
        Assert.Equal(520L, e.Totais["em_pe"]);
        Assert.Equal(6L, e.Totais["tombadas"]);
        Assert.Equal(new[] { Em(0), Em(3600) }, e.PorHora.Select(h => h.Hora));
        Assert.Equal(100L, e.PorHora[0].Contadores["em_pe"]);
        Assert.Equal(420L, e.PorHora[1].Contadores["em_pe"]);
        Assert.Equal(Em(60), e.PrimeiraLeituraEm);
        Assert.Equal(Em(3700), e.UltimaLeituraEm);
        Assert.Null(await servico.EstatisticasAsync(Guid.NewGuid(), Em(0), Em(7200)));
    }

    [Fact]
    public async Task Zeramento_FicaRegistradoComQuemEQuando_EATelaMostraOUltimo()
    {
        var id = await Equipamento("VISAO-01");

        _c.Tempo.Advance(TimeSpan.FromMinutes(1));
        await using (var db = _c.Banco.NovoContexto())
            await new EquipamentosVisaoService(db, _c.Tempo).RegistrarZeramentoAsync(id, _c.Usuario);
        _c.Tempo.Advance(TimeSpan.FromMinutes(1));
        DateTime segundo;
        await using (var db = _c.Banco.NovoContexto())
            segundo = await new EquipamentosVisaoService(db, _c.Tempo).RegistrarZeramentoAsync(id, _c.Usuario);

        var s = Assert.Single(await Situacao());

        Assert.Equal(Em(120), segundo);
        Assert.Equal(Em(120), s.ZeradoEm);
        Assert.Equal("Auditor", s.ZeradoPor);
        await using var verificacao = _c.Banco.NovoContexto();
        Assert.Equal(2, verificacao.ZeramentosVisao.Count());
    }

    [Fact]
    public async Task Acesso_TrazEnderecoEChave_ParaOBackendChamarOSistemaDeVisao()
    {
        var id = await Equipamento("VISAO-01", endereco: "http://192.168.10.50:8080/", chave: "segredo");

        await using var db = _c.Banco.NovoContexto();
        var servico = new EquipamentosVisaoService(db, _c.Tempo);
        var acesso = await servico.ObterAcessoAsync(id);

        Assert.Equal(new AcessoSistemaVisao(id, "VISAO-01", "http://192.168.10.50:8080", "segredo"), acesso);
        Assert.Null(await servico.ObterAcessoAsync(Guid.NewGuid()));
    }
}
