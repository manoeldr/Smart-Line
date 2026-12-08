namespace SmartLine.Desktop;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        // Primeiro a tela de abertura; a janela principal só aparece com o sistema pronto.
        Application.Run(new Inicializacao());
    }
}
