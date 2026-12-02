using SmartLine.Core.Coleta;
using SmartLine.Core.Entities.Global;
using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Enums;
using SmartLine.Core.Interfaces;
using SmartLine.Infrastructure.Coleta;
using static SmartLine.Tests.Infra.CenarioColeta;

namespace SmartLine.Tests.Infra;

/// <summary>
/// Trava do Modo Automático sobre o IoT: uma medição pelo PLC em andamento não pode ser
/// retomada nem listada como se fosse de WISE. O cenário tem uma coleta de WISE (Enchedora)
/// e, na mesma linha, uma medição automática (Paletizadora).
/// </summary>
public class IotIgnoraColetaAutomaticaTests : IDisposable
{
    private readonly CenarioColeta _c = new();
    private readonly Guid _automatica = Guid.NewGuid();

    public IotIgnoraColetaAutomaticaTests()
    {
        using var db = _c.Banco.NovoContexto();
        var linhaId = db.MaquinasLinha.Single(m => m.Id == _c.MaquinaLinha).LinhaId;
        var maquina = new Maquina { Id = Guid.NewGuid(), Nome = "Paletizadora", Ativo = true };
        var maquinaLinha = new MaquinaLinha { Id = Guid.NewGuid(), LinhaId = linhaId, MaquinaId = maquina.Id, VelocidadeNominal = 36000, Ativo = true };
        db.AddRange(maquina, maquinaLinha, new Acompanhamento
        {
            Id = _automatica,
            MaquinaLinhaId = maquinaLinha.Id,
            UsuarioId = _c.Usuario,
            IniciadoEm = T0.UtcDateTime,
            TempoDeteccaoParadaSegundos = 10,
            TipoColeta = TipoColeta.Automatico,
            ConfiguracaoPlc = "{}"
        });
        db.SaveChanges();
    }

    public void Dispose() => _c.Dispose();

    [Fact]
    public void ColetaIniciadaPeloIot_FicaMarcadaComoSemiAutomatico()
    {
        using var db = _c.Banco.NovoContexto();

        Assert.Equal(TipoColeta.SemiAutomatico, db.Acompanhamentos.Single(a => a.Id == _c.Acompanhamento).TipoColeta);
        Assert.Equal(TipoColeta.Automatico, db.Acompanhamentos.Single(a => a.Id == _automatica).TipoColeta);
    }

    [Fact]
    public async Task RetomadaDoIot_SoRetomaAColetaDeWise()
    {
        _c.Tempo.SetUtcNow(new DateTimeOffset(Em(3600)));

        await using var db = _c.Banco.NovoContexto();
        var retomadas = await new RetomadaColetaService(db, new RegistradorColeta(db), _c.Servico(db), _c.Tempo, new OpcoesColetaIot())
            .RetomarAsync();

        Assert.Equal(_c.Acompanhamento, Assert.Single(retomadas).AcompanhamentoId);

        // A medição automática fica intocada: nenhum período sem comunicação aberto para a máquina dela.
        await using var verificacao = _c.Banco.NovoContexto();
        var maquinaAutomatica = verificacao.Acompanhamentos.Single(a => a.Id == _automatica).MaquinaLinhaId;
        Assert.Empty(verificacao.PeriodosSemComunicacao.Where(p => p.MaquinaLinhaId == maquinaAutomatica));
    }

    /// <summary>
    /// É por aqui que o relógio do coletor de WISE (a cada segundo) descobre as coletas a
    /// vigiar. Se a medição automática aparecesse, ele a trataria como um WISE calado e, em
    /// 90 s, abriria um período sem comunicação numa máquina que o PLC está lendo normalmente.
    /// </summary>
    [Fact]
    public async Task RelogioDoColetorDeWise_NaoEnxergaAMedicaoAutomatica()
    {
        await using var db = _c.Banco.NovoContexto();
        var localizador = new LocalizadorColetaIot(db);
        var maquinaAutomatica = db.Acompanhamentos.Single(a => a.Id == _automatica).MaquinaLinhaId;

        Assert.Equal(_c.Acompanhamento, Assert.Single(await localizador.ColetasEmAndamentoAsync()).AcompanhamentoId);
        Assert.Null(await localizador.ColetaEmAndamentoAsync(maquinaAutomatica));
        Assert.NotNull(await localizador.ColetaEmAndamentoAsync(_c.MaquinaLinha));
    }

    [Fact]
    public async Task ListaDeColetasDoIot_NaoTrazAMedicaoAutomatica()
    {
        await using var db = _c.Banco.NovoContexto();

        var coletas = await _c.Servico(db).ListarEmAndamentoAsync();

        Assert.Equal(_c.Acompanhamento, Assert.Single(coletas).AcompanhamentoId);
    }
}
