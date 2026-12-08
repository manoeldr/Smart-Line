using System.Diagnostics;

namespace SmartLine.Desktop;

/// <summary>
/// A abertura do programa: mostra a <see cref="TelaInicial"/>, prepara o sistema atrás dela
/// (servidor local ou conexão com o servidor da rede) e só então abre a janela principal.
/// </summary>
internal sealed class Inicializacao : ApplicationContext
{
    /// <summary>Tempo mínimo da tela de abertura: se tudo já estiver pronto, ela não pisca e some.</summary>
    private static readonly TimeSpan TempoMinimo = TimeSpan.FromSeconds(1.5);

    private readonly Form1 _principal = new();
    private readonly TelaInicial _abertura;

    public Inicializacao()
    {
        // O tema é deste computador (preferencias.json): a abertura já aparece na cor certa.
        _principal.LerPreferencias();
        _abertura = new TelaInicial(_principal.Tema, Form1.VersaoDoAplicativo());

        // Fechar a janela principal encerra o programa (o servidor local é encerrado por ela).
        _principal.FormClosed += (_, _) => ExitThread();

        _abertura.Show();
        _ = AbrirAsync();
    }

    private async Task AbrirAsync()
    {
        var relogio = Stopwatch.StartNew();
        try
        {
            await _principal.PrepararAsync(_abertura.Etapa);

            var falta = TempoMinimo - relogio.Elapsed;
            if (falta > TimeSpan.Zero)
                await Task.Delay(falta);

            _principal.Show();
            _abertura.Encerrar();
            _principal.Activate();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Erro ao iniciar: {ex.Message}\n\n{ex.StackTrace}", "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
            // Sem janela principal não há quem encerre o servidor local: encerra aqui.
            _principal.EncerrarBackend();
            _abertura.Encerrar();
            ExitThread();
        }
    }
}
