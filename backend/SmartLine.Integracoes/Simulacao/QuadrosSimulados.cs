namespace SmartLine.Integracoes.Simulacao;

/// <summary>
/// A "imagem da câmera" do sistema de visão simulado: uma dúzia de quadros JPEG (garrafas
/// andando numa esteira) embutidos no programa, mostrados em sequência. Não tem relação com
/// os contadores — serve só para ver a imagem chegando e se mexendo na tela.
/// </summary>
public static class QuadrosSimulados
{
    public const int QuadrosPorSegundo = 6;

    private static readonly Lazy<IReadOnlyList<byte[]>> Carregados = new(Carregar);

    public static IReadOnlyList<byte[]> Todos => Carregados.Value;

    /// <summary>O quadro daquele instante: quem pedir no mesmo momento vê a mesma imagem.</summary>
    public static byte[] Em(DateTimeOffset instante)
    {
        var quadros = Todos;
        var indice = instante.ToUnixTimeMilliseconds() * QuadrosPorSegundo / 1000 % quadros.Count;
        return quadros[(int)indice];
    }

    private static IReadOnlyList<byte[]> Carregar()
    {
        var assembly = typeof(QuadrosSimulados).Assembly;
        var quadros = new List<byte[]>();
        foreach (var nome in assembly.GetManifestResourceNames()
                     .Where(n => n.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
                     .OrderBy(n => n, StringComparer.Ordinal))
        {
            using var origem = assembly.GetManifestResourceStream(nome)!;
            using var memoria = new MemoryStream();
            origem.CopyTo(memoria);
            quadros.Add(memoria.ToArray());
        }

        if (quadros.Count == 0)
            throw new InvalidOperationException("Os quadros da câmera simulada não foram embutidos (Simulacao/Quadros/*.jpg).");
        return quadros;
    }
}
