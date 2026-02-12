using Microsoft.Win32;

namespace NfsProcessor.App.Services;

/// <summary>
/// Adiciona ou remove o aplicativo da pasta de inicialização do Windows (Registry Run).
/// </summary>
public static class StartWithWindowsService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "NFS MONITOR";

    /// <summary>
    /// Define se o app deve iniciar com o Windows. True = adiciona ao registro, False = remove.
    /// </summary>
    public static bool SetEnabled(bool enable)
    {
        try
        {
            var exePath = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exePath))
                return false;

            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            if (key == null)
                return false;

            if (enable)
                key.SetValue(ValueName, exePath);
            else
                key.DeleteValue(ValueName, throwOnMissingValue: false);

            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Verifica se o app está configurado para iniciar com o Windows.
    /// </summary>
    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            var value = key?.GetValue(ValueName);
            return value != null && !string.IsNullOrEmpty(value.ToString());
        }
        catch
        {
            return false;
        }
    }
}
