using System.IO;
using System.Text.Json;
using NfsProcessor.App.Models;

namespace NfsProcessor.App.Services;

/// <summary>
/// Carrega e salva as pastas UPLOAD e DOWNLOAD em arquivo na pasta do aplicativo.
/// Valida acesso de leitura (UPLOAD) e escrita (DOWNLOAD).
/// </summary>
public class FolderConfigService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _configPath;

    public FolderConfigService()
    {
        // Config por usuário: %LocalAppData%\NfsProcessor\config.json
        // Cada usuário do Windows tem suas próprias pastas e preferências.
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(appData))
            appData = Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE") ?? ".", "AppData", "Local");
        var appDir = Path.Combine(appData, "NfsProcessor");
        Directory.CreateDirectory(appDir);
        _configPath = Path.Combine(appDir, "config.json");

        // Migração: se existir config antiga na pasta do exe, copia para AppData
        var legacyPath = Path.Combine(AppContext.BaseDirectory, "config.json");
        if (File.Exists(legacyPath) && !File.Exists(_configPath))
        {
            try
            {
                File.Copy(legacyPath, _configPath);
            }
            catch { /* ignora se falhar */ }
        }
    }

    private const string DefaultDownloadPath = @"\\192.168.0.9\clientes";

    private static AppConfig ApplyDefaults(AppConfig config)
    {
        if (string.IsNullOrWhiteSpace(config.DownloadPath))
            config.DownloadPath = DefaultDownloadPath;
        if (string.IsNullOrWhiteSpace(config.ApiClientesBaseUrl))
            config.ApiClientesBaseUrl = "http://192.168.0.47:3000";
        if (!config.StartWithWindows && string.IsNullOrEmpty(config.UploadPathTomado) && string.IsNullOrEmpty(config.UploadPathPrestado))
            config.StartWithWindows = true;
        return config;
    }

    public AppConfig Load()
    {
        AppConfig config;
        try
        {
            // Prioridade 1: paths gravados pelo instalador (pastas criadas pelo wizard)
            var appDir = Path.GetDirectoryName(_configPath)!;
            var pendingPath = Path.Combine(appDir, "pending-paths.json");
            if (File.Exists(pendingPath))
            {
                try
                {
                    var pendingJson = File.ReadAllText(pendingPath);
                    var pending = JsonSerializer.Deserialize<AppConfig>(pendingJson);
                    if (pending != null &&
                        (!string.IsNullOrWhiteSpace(pending.UploadPathTomado) ||
                         !string.IsNullOrWhiteSpace(pending.UploadPathPrestado)))
                    {
                        config = File.Exists(_configPath)
                            ? JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(_configPath)) ?? new AppConfig()
                            : new AppConfig();
                        if (!string.IsNullOrWhiteSpace(pending.UploadPathTomado))
                            config.UploadPathTomado = pending.UploadPathTomado.Replace('/', '\\');
                        if (!string.IsNullOrWhiteSpace(pending.UploadPathPrestado))
                            config.UploadPathPrestado = pending.UploadPathPrestado.Replace('/', '\\');
                        Save(config);
                        File.Delete(pendingPath);
                        return ApplyDefaults(config);
                    }
                }
                catch { /* ignora */ }
            }

            if (!File.Exists(_configPath))
                config = new AppConfig();
            else
            {
                var json = File.ReadAllText(_configPath);
                config = JsonSerializer.Deserialize<AppConfig>(json) ?? new AppConfig();
            }

            config = ApplyDefaults(config);

            // Primeira execução: preenche pastas UPLOAD com Desktop do usuário (NFS Tomados e NFS Prestados)
            if (ApplyDefaultDesktopPathsIfEmpty(config))
                Save(config);

            return config;
        }
        catch
        {
            return new AppConfig();
        }
    }

    /// <summary>
    /// Se UploadPathTomado e UploadPathPrestado estiverem vazios, cria as pastas NFS Tomados e NFS Prestados
    /// na Área de Trabalho do usuário e preenche o config. Retorna true se alterou o config.
    /// </summary>
    private static bool ApplyDefaultDesktopPathsIfEmpty(AppConfig config)
    {
        if (!string.IsNullOrWhiteSpace(config.UploadPathTomado) || !string.IsNullOrWhiteSpace(config.UploadPathPrestado))
            return false;

        try
        {
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            if (string.IsNullOrEmpty(desktop))
                desktop = Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE") ?? ".", "Desktop");
            if (string.IsNullOrEmpty(desktop))
                return false;

            var pathTomados = Path.Combine(desktop, "NFS Tomados");
            var pathPrestados = Path.Combine(desktop, "NFS Prestados");

            if (!Directory.Exists(pathTomados))
                Directory.CreateDirectory(pathTomados);
            if (!Directory.Exists(pathPrestados))
                Directory.CreateDirectory(pathPrestados);

            config.UploadPathTomado = pathTomados;
            config.UploadPathPrestado = pathPrestados;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void Save(AppConfig config)
    {
        var json = JsonSerializer.Serialize(config, JsonOptions);
        File.WriteAllText(_configPath, json);
    }

    /// <summary>Verifica se a pasta de upload existe e é legível.</summary>
    public (bool Ok, string? Error) ValidateUploadPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return (false, "Informe a pasta.");
        if (!Directory.Exists(path))
            return (false, "Pasta não existe.");
        try
        {
            _ = Directory.GetFiles(path);
            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, $"Sem permissão de leitura: {ex.Message}");
        }
    }

    /// <summary>Valida as duas pastas de upload (Tomado e Prestado).</summary>
    public (bool Ok, string? Error) ValidateUploadPaths(string? pathTomado, string? pathPrestado)
    {
        if (string.IsNullOrWhiteSpace(pathTomado))
            return (false, "Informe a pasta UPLOAD NFS - Tomado.");
        if (string.IsNullOrWhiteSpace(pathPrestado))
            return (false, "Informe a pasta UPLOAD NFS - Prestado.");
        var (okT, errT) = ValidateUploadPath(pathTomado);
        if (!okT) return (false, $"NFS - Tomado: {errT}");
        var (okP, errP) = ValidateUploadPath(pathPrestado);
        if (!okP) return (false, $"NFS - Prestado: {errP}");
        return (true, null);
    }

    /// <summary>Verifica se a pasta de download existe (ou pode ser criada) e é acessível. Não exige escrita na raiz (em rede a escrita pode ser só em subpastas).</summary>
    public (bool Ok, string? Error) ValidateDownloadPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return (false, "Informe a pasta de DOWNLOAD (rede).");

        try
        {
            if (!Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
            }
            else
            {
                // Só verifica se consegue acessar (listar). Em shares de rede às vezes não se pode gravar na raiz, mas sim nas subpastas que o app cria.
                _ = Directory.GetFileSystemEntries(path);
            }
            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, $"Pasta de DOWNLOAD inacessível: {ex.Message}");
        }
    }
}
