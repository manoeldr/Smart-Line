using System.Text.Json;
using SmartLine.Integracoes.Visao;

namespace SmartLine.Tests.Integracoes;

public class ValidadorLeituraVisaoTests
{
    private static readonly DateTimeOffset Agora = new(2026, 11, 27, 15, 5, 0, TimeSpan.Zero);
    private const string Id = "3f2c9a1e-7b4d-4c1a-9e2f-5d6a7b8c9d01";

    /// <summary>Lê como a API lê (camelCase). O JSON vem com aspas simples, para caber numa linha.</summary>
    internal static LeituraVisaoRecebida Ler(string json) =>
        JsonSerializer.Deserialize<LeituraVisaoRecebida>(json.Replace('\'', '"'), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

    private static string Leitura(
        string id = $"'{Id}'",
        string equipamento = "'VISAO-01'",
        string horario = "'2026-11-27T15:04:05.250Z'",
        string contadores = "{'em_pe':184230,'tombadas':412}") =>
        $"{{'id':{id},'equipamento':{equipamento},'horario':{horario},'contadores':{contadores}}}";

    [Fact]
    public void LeituraDoContrato_Vale()
    {
        var (leitura, motivo) = ValidadorLeituraVisao.Validar(Ler(Leitura()), Agora);

        Assert.Null(motivo);
        Assert.Equal(Guid.Parse(Id), leitura!.Id);
        Assert.Equal("VISAO-01", leitura.Equipamento);
        Assert.Equal(new DateTime(2026, 11, 27, 15, 4, 5, 250, DateTimeKind.Utc), leitura.HorarioUtc);
        Assert.Equal("{\"em_pe\":184230,\"tombadas\":412}", leitura.ContadoresJson);
    }

    [Fact]
    public void HorarioComFusoDeBrasilia_ViraUtc()
    {
        var (leitura, motivo) = ValidadorLeituraVisao.Validar(Ler(Leitura(horario: "'2026-11-27T12:04:05-03:00'")), Agora);

        Assert.Null(motivo);
        Assert.Equal(new DateTime(2026, 11, 27, 15, 4, 5, DateTimeKind.Utc), leitura!.HorarioUtc);
        Assert.Equal(DateTimeKind.Utc, leitura.HorarioUtc.Kind);
    }

    [Fact]
    public void CodigoDoEquipamento_VaiParaAFormaCanonica()
    {
        var (leitura, _) = ValidadorLeituraVisao.Validar(Ler(Leitura(equipamento: "' visao-01 '")), Agora);

        Assert.Equal("VISAO-01", leitura!.Equipamento);
    }

    [Fact]
    public void TipoDeGarrafaNovo_EhGuardadoJuntoDosOutros()
    {
        var (leitura, motivo) = ValidadorLeituraVisao.Validar(
            Ler(Leitura(contadores: "{'em_pe':10,'tombadas':2,'sem_tampa':1}")), Agora);

        Assert.Null(motivo);
        Assert.Equal("{\"em_pe\":10,\"tombadas\":2,\"sem_tampa\":1}", leitura!.ContadoresJson);
    }

    [Fact]
    public void HorarioAteCincoMinutosNoFuturo_Vale_AlemDisso_Recusa()
    {
        var (dentro, _) = ValidadorLeituraVisao.Validar(Ler(Leitura(horario: "'2026-11-27T15:10:00Z'")), Agora);
        var (fora, motivo) = ValidadorLeituraVisao.Validar(Ler(Leitura(horario: "'2026-11-27T15:10:01Z'")), Agora);

        Assert.NotNull(dentro);
        Assert.Null(fora);
        Assert.Contains("no futuro", motivo);
    }

    [Theory]
    [InlineData("id", "'abc'", "id não é um UUID")]
    [InlineData("id", "null", "id não é um UUID")]
    [InlineData("id", "'00000000-0000-0000-0000-000000000000'", "id não é um UUID")]
    [InlineData("equipamento", "null", "equipamento não informado")]
    [InlineData("equipamento", "'  '", "equipamento não informado")]
    [InlineData("equipamento", "'VISÃO 01'", "equipamento inválido")]
    [InlineData("horario", "null", "horario não informado")]
    [InlineData("horario", "'2026-11-27T15:04:05'", "horario sem fuso")]
    [InlineData("horario", "'27/11/2026 15:04'", "horario inválido")]
    [InlineData("horario", "'2026-13-45T15:04:05Z'", "horario inválido")]
    [InlineData("contadores", "null", "contadores não informados")]
    [InlineData("contadores", "{}", "contadores não informados")]
    [InlineData("contadores", "{'em_pe':-1,'tombadas':0}", "contador em_pe negativo ou não inteiro")]
    [InlineData("contadores", "{'em_pe':1.5,'tombadas':0}", "contador em_pe negativo ou não inteiro")]
    [InlineData("contadores", "{'em_pe':'10','tombadas':0}", "contador em_pe negativo ou não inteiro")]
    [InlineData("contadores", "{'em_pe':10}", "falta o contador tombadas")]
    [InlineData("contadores", "{'tombadas':10}", "falta o contador em_pe")]
    public void Recusa(string campo, string valor, string motivoEsperado)
    {
        // Parte da leitura boa e troca um campo só.
        var json = campo switch
        {
            "id" => Leitura(id: valor),
            "equipamento" => Leitura(equipamento: valor),
            "horario" => Leitura(horario: valor),
            _ => Leitura(contadores: valor)
        };

        var (leitura, motivo) = ValidadorLeituraVisao.Validar(Ler(json), Agora);

        Assert.Null(leitura);
        Assert.Contains(motivoEsperado, motivo);
    }

    [Fact]
    public void LeituraNula_Recusa()
    {
        var (leitura, motivo) = ValidadorLeituraVisao.Validar(null, Agora);

        Assert.Null(leitura);
        Assert.Equal("Leitura vazia", motivo);
    }
}
