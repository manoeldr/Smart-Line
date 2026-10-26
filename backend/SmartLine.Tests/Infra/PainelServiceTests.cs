using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Services;
using SmartLine.Infrastructure.Repositories;
using static SmartLine.Tests.Infra.CenarioColeta;

namespace SmartLine.Tests.Infra;

/// <summary>
/// Painel de fábrica (a tela sem login, aberta pelo navegador da rede): devolve as linhas em
/// medição no mesmo formato que os blocos do Overview consomem, com os mesmos números das
/// telas do sistema — e nada além da situação de hoje.
/// </summary>
public class PainelServiceTests : IDisposable
{
    private readonly CenarioColeta _c = new();

    public void Dispose() => _c.Dispose();

    private PainelService Servico(SmartLine.Infrastructure.Data.SmartLineDbContext db) =>
        new(new ClienteService(db, new OeeService()), new DashboardService(db, new OeeService()));

    private async Task<IList<Core.Interfaces.PainelClienteDto>> Painel(SmartLine.Infrastructure.Data.SmartLineDbContext db) =>
        await Servico(db).ObterAsync(T0.UtcDateTime.AddHours(-1), T0.UtcDateTime.AddDays(1));

    [Fact]
    public async Task LinhaEmMedicao_VemComOOverviewEAVisaoDaLinha()
    {
        await _c.Consolidar(Em(1800), garrafas: 500, rejeito: 7);

        await using var db = _c.Banco.NovoContexto();
        var cliente = Assert.Single(await Painel(db));
        var linha = Assert.Single(cliente.Linhas);
        var detalhe = (await new SessaoDetalheService(db, new OeeService()).GetUltimaSessaoDetalheAsync(_c.MaquinaLinha))!;

        Assert.Equal(("Cliente", "Linha 1"), (cliente.Nome, linha.Linha.Nome));

        // Bloco dos cards: a máquina com a situação de agora (o mesmo do Overview)
        var maquina = Assert.Single(linha.Linha.Maquinas);
        Assert.Equal(("Enchedora", true, "Rodando"), (maquina.MaquinaNome, maquina.SessaoAtiva, maquina.Status));

        // Bloco dos indicadores: a visão Linha do Dashboard, pela máquina de referência
        Assert.Equal((detalhe.Oee, detalhe.Disponibilidade, detalhe.Qualidade, 500),
            (linha.Geral.Oee, linha.Geral.Disponibilidade, linha.Geral.Qualidade, linha.Geral.Producao));
        Assert.Equal("Enchedora", linha.Geral.MaquinaReferencia);

        // Os três fatores de cada máquina: é com eles que as meias-luas passam por uma máquina
        // de cada vez quando a crítica não está medindo — sem buscar o detalhe da sessão.
        var resumo = Assert.Single(linha.Geral.Maquinas);
        Assert.Equal((detalhe.Oee, detalhe.Disponibilidade, detalhe.Eficiencia, detalhe.Qualidade),
            (resumo.Oee, resumo.Disponibilidade, resumo.Performance, resumo.Qualidade));
    }

    [Fact]
    public async Task ParadaEmCurso_ChegaNaSituacaoDaMaquinaENosMotivosDaLinha()
    {
        // As regras padrão do Semi Automático classificam como Externa: o sensor mostra que a
        // causa está fora da máquina.
        var falta = _c.Classificacao("Falta de garrafas na entrada");
        await _c.Registrar(new SmartLine.Core.Coleta.ParadaIniciada(Em(600), falta));

        await using var db = _c.Banco.NovoContexto();
        var linha = Assert.Single(Assert.Single(await Painel(db)).Linhas);
        var maquina = Assert.Single(linha.Linha.Maquinas);

        Assert.Equal(("ParadaExterna", "Falta de garrafas na entrada"), (maquina.Status, maquina.MotivoParadaAtual));

        // E entra nas paradas da linha, que alimentam o gráfico de motivos
        Assert.Single(linha.Geral.ParadasPorMotivo, m => m.Motivo == "Falta de garrafas na entrada");
    }

    [Fact]
    public async Task SemNenhumaMedicaoEmAndamento_PainelVazio()
    {
        // Linha parada não entra no painel, mesmo tendo medido hoje: é painel de medição.
        await _c.Consolidar(Em(1800), garrafas: 500);
        await using (var db = _c.Banco.NovoContexto())
            await _c.Servico(db).FinalizarAsync(_c.Acompanhamento, _c.Usuario, false);

        await using var ctx = _c.Banco.NovoContexto();
        Assert.Empty(await Painel(ctx));
    }

    [Fact]
    public async Task MaquinaSemMedicao_VemJuntoPeloContextoDaLinha()
    {
        using (var db = _c.Banco.NovoContexto())
        {
            var enchedora = db.MaquinasLinha.Single(m => m.Id == _c.MaquinaLinha);
            db.MaquinasLinha.Add(new MaquinaLinha
            {
                Id = Guid.NewGuid(), LinhaId = enchedora.LinhaId, MaquinaId = _c.MaquinaCatalogo,
                VelocidadeNominal = 36000, Ativo = true, Ordem = 2
            });
            db.SaveChanges();
        }

        await using var ctx = _c.Banco.NovoContexto();
        var linha = Assert.Single(Assert.Single(await Painel(ctx)).Linhas);

        // As duas máquinas aparecem (a linha está medindo), mas só uma tem sessão
        Assert.Equal(2, linha.Linha.Maquinas.Count);
        Assert.Single(linha.Linha.Maquinas, m => !m.SessaoAtiva);
        Assert.Single(linha.Geral.Maquinas, m => m.TemSessao);
    }

    [Fact]
    public async Task ClienteInativo_NaoApareceNoPainel()
    {
        using (var db = _c.Banco.NovoContexto())
        {
            db.Clientes.Single().Ativo = false;
            db.SaveChanges();
        }

        await using var ctx = _c.Banco.NovoContexto();
        Assert.Empty(await Painel(ctx));
    }

    [Fact]
    public async Task LinhaInativa_NaoAparece()
    {
        using (var db = _c.Banco.NovoContexto())
        {
            db.Linhas.Single().Ativo = false;
            db.SaveChanges();
        }

        await using var ctx = _c.Banco.NovoContexto();
        Assert.Empty(await Painel(ctx));
    }
}
