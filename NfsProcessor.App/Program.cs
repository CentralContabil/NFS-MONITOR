using System.IO;
using System.Windows;

namespace NfsProcessor.App;

/// <summary>
/// Ponto de entrada: registra erros em arquivo de log quando o app não abre (ex.: ao clicar no .exe).
/// </summary>
public static class Program
{
    private static string LogPath => Path.Combine(
        AppContext.BaseDirectory,
        "NfsMonitor_erro.log");

    [STAThread]
    public static int Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, evt) =>
        {
            var ex = (Exception)evt.ExceptionObject;
            WriteLog($"UnhandledException: {ex.Message}\n{ex.StackTrace}");
            try { System.Windows.MessageBox.Show(ex.Message + "\n\nVer detalhes em: " + LogPath, "Erro", MessageBoxButton.OK, MessageBoxImage.Error); } catch { }
        };

        try
        {
            WriteLog("Iniciando aplicação...");
            var app = new App();
            app.InitializeComponent();
            app.DispatcherUnhandledException += (_, evt) =>
            {
                WriteLog($"DispatcherUnhandledException: {evt.Exception.Message}\n{evt.Exception.StackTrace}");
                System.Windows.MessageBox.Show(evt.Exception.Message + "\n\nVer detalhes em: " + LogPath, "Erro", MessageBoxButton.OK, MessageBoxImage.Error);
                evt.Handled = true;
            };
            app.Run();
            return 0;
        }
        catch (Exception ex)
        {
            WriteLog($"Startup Exception: {ex.Message}\n{ex.StackTrace}");
            try
            {
                System.Windows.MessageBox.Show(
                    ex.Message + "\n\nDetalhes foram salvos em:\n" + LogPath,
                    "NFS MONITOR - Erro ao abrir",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            catch
            {
                File.WriteAllText(LogPath, ex.ToString());
            }
            return 1;
        }
    }

    private static void WriteLog(string text)
    {
        try
        {
            var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {text}\n";
            File.AppendAllText(LogPath, line);
        }
        catch { }
    }
}
