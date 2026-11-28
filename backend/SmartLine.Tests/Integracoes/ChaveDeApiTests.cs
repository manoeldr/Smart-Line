using SmartLine.Integracoes.ChavesApi;

namespace SmartLine.Tests.Integracoes;

public class ChaveDeApiTests
{
    [Fact]
    public void Gerar_TemPrefixoE48Hexadecimais_ENuncaRepete()
    {
        var a = ChaveDeApi.Gerar();
        var b = ChaveDeApi.Gerar();

        Assert.StartsWith("sls_", a);
        Assert.Equal(4 + 48, a.Length);
        Assert.Matches("^sls_[0-9a-f]{48}$", a);
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Hash_EhSha256EmHexMinusculo_EIgnoraEspacosNasPontas()
    {
        var chave = ChaveDeApi.Gerar();

        var hash = ChaveDeApi.Hash(chave);

        Assert.Matches("^[0-9a-f]{64}$", hash);
        Assert.Equal(hash, ChaveDeApi.Hash($"  {chave}\n"));
        Assert.NotEqual(hash, ChaveDeApi.Hash(ChaveDeApi.Gerar()));
        // Valor conhecido do SHA-256, para o hash não mudar sem querer (invalidaria as chaves em campo).
        Assert.Equal("2c26b46b68ffc68ff99b453c1d30413413422d706483bfa0f98a5e886266e7ae", ChaveDeApi.Hash("foo"));
    }

    [Theory]
    [InlineData("sls_0123456789abcdef", "cdef")]
    [InlineData("abc", "abc")]
    public void Final_SaoOsUltimosQuatro(string chave, string final) =>
        Assert.Equal(final, ChaveDeApi.Final(chave));
}
