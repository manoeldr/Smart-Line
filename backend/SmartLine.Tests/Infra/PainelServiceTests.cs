using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Services;
using SmartLine.Infrastructure.Repositories;
using static SmartLine.Tests.Infra.CenarioColeta;

namespace SmartLine.Tests.Infra;

/// <summary>
/// Painel de fábrica (a tela sem login, aberta pelo navegador da rede): mostra as linhas em
/// medição com os mesmos números das telas do sistema, e nada além da situação de hoje.
/// </summary>
public class PainelServiceTests : IDisposable
{
    private readonly CenarioColeta _c = new();

    public void Dispose() => _c.Dispose();

    private PainelService Servico(SmartLine.Infrastructure.Data.SmartLineDbContext db) =>
        new(new ClienteService(db, new OeeService()), new DashboardService(db, new OeeService()));

    [Fact]
    public async Task MaquinaEmMedicao_ComOsMesmosNumerosDoDashboard()
    {
        await _c.Consolidar(Em(1800), garrafas: 500, rejeito: 7);

        await using var db = _c.Banco.NovoContexto();
        var cliente = Assert.Single(await Servico(db).ObterAsync(T0.UtcDateTime.AddHours(-1), T0.UtcDateTime.AddDays(1)));
        var linha = Assert.Single(cliente.Linhas);
        var maquina = Assert.Single(linha.Maquinas);
        var detalhe = (await new SessaoDetalheService(db, new OeeService()).GetUltimaSessaoDetalheAsync(_c.MaquinaLinha))!;

        Assert.Equal(("Cliente", "Linha 1", "Enchedora"), (cliente.Nome, linha.Nome, maquina.Nome));
        Assert.Equal((true, "Rodando", (string?)null), (maquina.EmMedicao, maquina.Situacao, maquina.MotivoParada));
        Assert.Equal((detalhe.Oee, 500, 7), (maquina.Oee, maquina.Producao, maquina.Refugo));
        // A linha traz os indicadores da visão Linha do Dashboard, pela máquina de referência
        Assert.Equal((detalhe.Oee, detalhe.Disponibilidade, detalhe.Qualidade, 500), (linha.Oee, linha.Disponibilidade, linha.Qualidade, linha.Producao));
        Assert.Equal("Enchedora", linha.MaquinaReferencia);
        // A coleta em andamento vai no DTO para a API trocar por "sem comunicação" quando o WISE cala
        Assert.Equal(_c.Acompanhamento.ToString(), maquina.AcompanhamentoId);
    }

    [Fact]
    public async Task ParadaEmCurso_MostraOTipoEOMotivo()
    {
        // As regras padrão do Semi Automático classificam como Externa: o sensor mostra que a
        // causa está fora da máquina.
        var falta = _c.Classificacao("Falta de garrafas na entrada");
        await _c.Registrar(new SmartLine.Core.Coleta.ParadaIniciada(Em(600), falta));

        Assert.Equal(("ParadaExterna", "Falta de garrafas na entrada"), await SituacaoEMotivo());
    }

    [Fact]
    public async Task ParadaSemClassificacao_ContaComoInternaESemMotivo()
    {
        await _c.Registrar(new SmartLine.Core.Coleta.ParadaIniciada(Em(600), SmartLine.Core.Coleta.ClassificacaoParada.NaoClassificada));

        // Sem causa identificada conta como Interna (o painel mostra "Parada interna · sem motivo").
        Assert.Equal(("ParadaInterna", (string?)null), await SituacaoEMotivo());
    }

    private async Task<(string, string?)> SituacaoEMotivo()
    {
        await using var db = _c.Banco.NovoContexto();
        var painel = await Servico(db).ObterAsync(T0.UtcDateTime.AddHours(-1), T0.UtcDateTime.AddDays(1));
        var maquina = Assert.Single(Assert.Single(Assert.Single(painel).Linhas).Maquinas);
        return (maquina.Situacao, maquina.MotivoParada);
    }

    [Fact]
    public async Task SemNenhumaMedicaoEmAndamento_PainelVazio()
    {
        // Linha parada não entra no painel, mesmo tendo medido hoje: é painel de medição.
        await _c.Consolidar(Em(1800), garrafas: 500);
        await using (var db = _c.Banco.NovoContexto())
            await _c.Servico(db).FinalizarAsync(_c.Acompanhamento, _c.Usuario, false);

        await using var ctx = _c.Banco.NovoContexto();
        Assert.Empty(await Servico(ctx).ObterAsync(T0.UtcDateTime.AddHours(-1), T0.UtcDateTime.AddDays(1)));
    }

    [Fact]
    public async Task MaquinaSemMedicaoNoDia_ApareceSemOeeEmVezDeZero()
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
        var linha = Assert.Single(Assert.Single(await Servico(ctx).ObterAsync(T0.UtcDateTime.AddHours(-1), T0.UtcDateTime.AddDays(1))).Linhas);
        var semMedicao = linha.Maquinas.Single(m => m.AcompanhamentoId is null);

        // A linha entrou porque a Enchedora está medindo; a outra máquina vem junto, pelo contexto.
        Assert.Equal((false, "SemSessao", (double?)null), (semMedicao.EmMedicao, semMedicao.Situacao, semMedicao.Oee));
        Assert.Equal((0, 0, 0d, 0), (semMedicao.Producao, semMedicao.Refugo, semMedicao.TempoParadoMs, semMedicao.NumParadas));
        Assert.Equal(2, linha.Maquinas.Count);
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
        Assert.Empty(await Servico(ctx).ObterAsync(T0.UtcDateTime.AddHours(-1), T0.UtcDateTime.AddDays(1)));
    }

    [Fact]
    public async Task LinhaInativa_NaoApareceEClienteSemLinhaFicaDeFora()
    {
        using (var db = _c.Banco.NovoContexto())
        {
            db.Linhas.Single().Ativo = false;
            db.SaveChanges();
        }

        await using var ctx = _c.Banco.NovoContexto();
        Assert.Empty(await Servico(ctx).ObterAsync(T0.UtcDateTime.AddHours(-1), T0.UtcDateTime.AddDays(1)));
    }
}
