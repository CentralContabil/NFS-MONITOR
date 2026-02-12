using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace NfsProcessor.Core.Services;

/// <summary>
/// Observa a pasta de UPLOAD (local) e dispara evento quando chega arquivo .pdf ou .xml.
/// Aplica um pequeno atraso para evitar processar arquivo ainda em gravação.
/// </summary>
public class UploadFolderWatcher : IDisposable
{
    private FileSystemWatcher? _watcher;
    private readonly ConcurrentDictionary<string, DateTime> _recentFiles = new();
    private static readonly TimeSpan ProcessDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan SizeStableInterval = TimeSpan.FromMilliseconds(500);
    private static readonly string[] AllowedExtensions = { ".pdf", ".xml" };

    /// <summary>
    /// Disparado quando um novo arquivo .pdf ou .xml aparece na pasta (após o atraso).
    /// </summary>
    public event EventHandler<string>? FileArrived;

    public bool IsWatching => _watcher?.EnableRaisingEvents ?? false;

    public void Start(string uploadPath)
    {
        Stop();
        if (string.IsNullOrWhiteSpace(uploadPath) || !Directory.Exists(uploadPath))
            return;

        _watcher = new FileSystemWatcher(uploadPath)
        {
            Filter = "*.*",
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite
        };
        _watcher.Created += OnCreated;
        _watcher.EnableRaisingEvents = true;
    }

    public void Stop()
    {
        if (_watcher == null) return;
        _watcher.EnableRaisingEvents = false;
        _watcher.Created -= OnCreated;
        _watcher.Dispose();
        _watcher = null;
        _recentFiles.Clear();
    }

    private void OnCreated(object sender, FileSystemEventArgs e)
    {
        var ext = Path.GetExtension(e.FullPath).ToLowerInvariant();
        if (!AllowedExtensions.Any(e => string.Equals(e, ext, StringComparison.OrdinalIgnoreCase)))
            return;

        var key = e.FullPath;
        _recentFiles[key] = DateTime.UtcNow;

        Task.Run(async () =>
        {
            await Task.Delay(ProcessDelay).ConfigureAwait(false);
            if (!_recentFiles.TryRemove(key, out _))
                return;
            try
            {
                if (!File.Exists(key)) return;
                // Garantir que o arquivo não está mais sendo gravado (tamanho estável)
                var len1 = new FileInfo(key).Length;
                await Task.Delay(SizeStableInterval).ConfigureAwait(false);
                if (!File.Exists(key)) return;
                var len2 = new FileInfo(key).Length;
                if (len1 != len2) return; // ainda em gravação
                FileArrived?.Invoke(this, key);
            }
            catch { /* arquivo em uso ou removido */ }
        });
    }

    public void Dispose() => Stop();
}
