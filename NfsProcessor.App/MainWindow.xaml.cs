using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Forms;
using System.Drawing.Drawing2D;
using MaterialDesignThemes.Wpf;
using NfsProcessor.App.Models;
using NfsProcessor.App.Services;
using NfsProcessor.Core.Models;
using NfsProcessor.Core.Services;
using Application = System.Windows.Application;

namespace NfsProcessor.App;

public enum LogLevel { Info, Success, Error }

public partial class MainWindow : Window
{
    // Chaves de recursos para o log: Azul=padrão, Verde=sucesso, Vermelho=erro (tema escuro = tons claros)
    private const string LogResourceInfo = "LogInfoBrush";
    private const string LogResourceSuccess = "LogSuccessBrush";
    private const string LogResourceError = "LogErrorBrush";
    private readonly FolderConfigService _configService = new();
    private readonly UploadFolderWatcher _watcherTomado = new();
    private readonly UploadFolderWatcher _watcherPrestado = new();
    private readonly MatchService _matchService = new();
    private readonly CopyToNetworkService _copyService = new();
    private readonly ClientesApiService _clientesApi = new();
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private bool _apiUrlLocked = true;
    private NotifyIcon? _trayIcon;
    private System.Drawing.Icon? _lastTrayIcon; // para Dispose ao trocar ícone
    private DispatcherTimer? _trayBlinkTimer;
    private bool _trayBlinkOn; // alterna para efeito de piscar quando monitoramento ativo

    public MainWindow()
    {
        InitializeComponent();
        // Pasta python ao lado do executável (AppContext.BaseDirectory funciona com publish single-file)
        var baseDir = AppContext.BaseDirectory;
        PythonExtractorRunner.ScriptDirectory = Path.Combine(baseDir, "python");
        LoadConfig();
        ApplyTheme(_configService.Load().UseDarkTheme);
        Loaded += MainWindow_Loaded;
        _copyService.OnLog = (msg, isErro) =>
        {
            var level = isErro ? LogLevel.Error : (msg.Contains("[OK]") ? LogLevel.Success : LogLevel.Info);
            AppendLog(msg, level);
        };
        _watcherTomado.FileArrived += (_, path) => Watcher_FileArrived(path, isFromTomadoFolder: true);
        _watcherPrestado.FileArrived += (_, path) => Watcher_FileArrived(path, isFromTomadoFolder: false);
        _matchService.PdfExtractionFailed += (_, fileName) => AppendLog($"[ERRO] [PDF] Não foi possível ler o arquivo — {fileName}", LogLevel.Error);
        _matchService.XmlExtractionFailed += (_, fileName) => AppendLog($"[ERRO] [XML] Não foi possível ler o arquivo — {fileName}", LogLevel.Error);
        _matchService.XmlProcessed += MatchService_XmlProcessed;
        _matchService.PdfProcessed += MatchService_PdfProcessed;
        SetupTrayIcon();
        Closing += MainWindow_Closing;
    }

    private void SetupTrayIcon()
    {
        _trayIcon = new NotifyIcon
        {
            Text = "NFS MONITOR - Portal Nacional",
            Visible = true
        };
        UpdateTrayIcon(monitoringActive: false);

        var menu = new ContextMenuStrip();
        var abrir = new ToolStripMenuItem("Abrir");
        abrir.Click += (_, _) => ShowFromTray();
        var sair = new ToolStripMenuItem("Sair");
        sair.Click += (_, _) => ExitFromTray();
        menu.Items.Add(abrir);
        menu.Items.Add(sair);
        _trayIcon.ContextMenuStrip = menu;
        _trayIcon.DoubleClick += (_, _) => ShowFromTray();
    }

    /// <summary>Atualiza o ícone da bandeja: luz verde 3D piscando = ativo, vermelha = parado.</summary>
    private void UpdateTrayIcon(bool monitoringActive)
    {
        if (_trayIcon == null) return;
        try
        {
            var newIcon = CreateTrayIcon(monitoringActive, _trayBlinkOn);
            if (newIcon != null)
            {
                _lastTrayIcon?.Dispose();
                _lastTrayIcon = newIcon;
                _trayIcon.Icon = newIcon;
                _trayIcon.Text = monitoringActive
                    ? "NFS MONITOR — Monitoramento ativo"
                    : "NFS MONITOR — Parado";
            }
        }
        catch
        {
            _trayIcon.Icon = System.Drawing.SystemIcons.Application;
        }
    }

    /// <summary>Desenha ícone da bandeja: design moderno (círculo azul + N plana) com indicador de status (verde=ativo, vermelho=parado).</summary>
    private static System.Drawing.Icon? CreateTrayIcon(bool monitoringActive, bool blinkOn)
    {
        try
        {
            const int size = 32;
            using var bmp = new System.Drawing.Bitmap(size, size);
            using (var g = System.Drawing.Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                // Círculo azul sólido (igual ao app.ico)
                using var blueBrush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(255, 25, 118, 210));
                g.FillEllipse(blueBrush, 0, 0, size, size);

                // "N" branca plana, centralizada
                using var font = new System.Drawing.Font("Segoe UI", 16, System.Drawing.FontStyle.Bold);
                using var brushWhite = new System.Drawing.SolidBrush(System.Drawing.Color.White);
                var sf = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                };
                g.DrawString("N", font, brushWhite, new System.Drawing.RectangleF(0, 0, size, size), sf);

                // Indicador de status no canto inferior direito
                const int badgeX = 18, badgeY = 18, badgeSize = 10;
                if (monitoringActive)
                {
                    var centerGreen = blinkOn
                        ? System.Drawing.Color.FromArgb(255, 0, 230, 118)  // verde vivo
                        : System.Drawing.Color.FromArgb(255, 0, 176, 80);   // verde mais escuro
                    var edgeGreen = System.Drawing.Color.FromArgb(255, 0, 150, 68);
                    using (var path = new GraphicsPath())
                    {
                        path.AddEllipse(badgeX, badgeY, badgeSize, badgeSize);
                        using (var grad = new PathGradientBrush(path))
                        {
                            grad.CenterColor = centerGreen;
                            grad.SurroundColors = new[] { edgeGreen };
                            grad.FocusScales = new System.Drawing.PointF(0.3f, 0.3f);
                            g.FillEllipse(grad, badgeX, badgeY, badgeSize, badgeSize);
                        }
                    }
                    using (var highlight = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(blinkOn ? 180 : 90, 255, 255, 255)))
                        g.FillEllipse(highlight, badgeX + 1, badgeY + 1, 3, 3);
                }
                else
                {
                    using var redBrush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(255, 198, 40, 40));
                    g.FillEllipse(redBrush, badgeX, badgeY, badgeSize, badgeSize);
                }
            }
            var hIcon = bmp.GetHicon();
            return (System.Drawing.Icon)System.Drawing.Icon.FromHandle(hIcon).Clone();
        }
        catch
        {
            return null;
        }
    }

    private void StartTrayBlinkTimer()
    {
        StopTrayBlinkTimer();
        _trayBlinkTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(550)
        };
        _trayBlinkTimer.Tick += (_, _) =>
        {
            _trayBlinkOn = !_trayBlinkOn;
            UpdateTrayIcon(monitoringActive: true);
        };
        _trayBlinkTimer.Start();
    }

    private void StopTrayBlinkTimer()
    {
        _trayBlinkTimer?.Stop();
        _trayBlinkTimer = null;
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        e.Cancel = true;
        Hide();
        _trayIcon?.ShowBalloonTip(3000, "NFS-e Processor", "Aplicativo continua em execução. Use o ícone ao lado do relógio para abrir ou sair.", ToolTipIcon.Info);
    }

    private void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void ExitFromTray()
    {
        Closing -= MainWindow_Closing;
        StopTrayBlinkTimer();
        _lastTrayIcon?.Dispose();
        _lastTrayIcon = null;
        _trayIcon?.Dispose();
        _trayIcon = null;
        Application.Current.Shutdown();
    }

    private void LoadConfig()
    {
        var config = _configService.Load();
        TxtUploadTomado.Text = config.UploadPathTomado ?? "";
        TxtUploadPrestado.Text = config.UploadPathPrestado ?? "";
        TxtDownload.Text = config.DownloadPath ?? "";
        const string defaultApiUrl = "http://192.168.0.47:3000";
        var url = (config.ApiClientesBaseUrl ?? "").Trim();
        if (string.IsNullOrWhiteSpace(url) || url.Contains("localhost", StringComparison.OrdinalIgnoreCase))
        {
            url = defaultApiUrl;
            config.ApiClientesBaseUrl = url;
            _configService.Save(config);
        }
        TxtApiClientes.Text = url;
        _apiUrlLocked = true;
        TxtApiClientes.IsReadOnly = true;
        TxtApiClientes.IsEnabled = false;
        IconApiUrlLock.Kind = PackIconKind.Lock;
        ToggleTheme.IsChecked = config.UseDarkTheme;
        ToggleStartWithWindows.IsChecked = config.StartWithWindows;
        // Garante que o registro está em sync com a preferência salva
        StartWithWindowsService.SetEnabled(config.StartWithWindows);
    }

    private void MainWindow_Loaded(object? sender, RoutedEventArgs e)
    {
        Loaded -= MainWindow_Loaded;
        // Altura máxima do monitor (área útil), largura mantida em 720
        var screen = System.Windows.Forms.Screen.PrimaryScreen;
        if (screen != null)
            Height = screen.WorkingArea.Height;
        var pathTomado = TxtUploadTomado.Text?.Trim() ?? "";
        var pathPrestado = TxtUploadPrestado.Text?.Trim() ?? "";
        var download = TxtDownload.Text?.Trim() ?? "";
        var (okUp, _) = _configService.ValidateUploadPaths(pathTomado, pathPrestado);
        var (okDown, _) = _configService.ValidateDownloadPath(download);
        if (okUp && okDown)
            BtnStart_Click(this, e);
    }

    private void SaveConfig()
    {
        var current = _configService.Load();
        _configService.Save(new AppConfig
        {
            UploadPathTomado = TxtUploadTomado.Text ?? "",
            UploadPathPrestado = TxtUploadPrestado.Text ?? "",
            DownloadPath = TxtDownload.Text ?? "",
            ApiClientesBaseUrl = TxtApiClientes.Text?.Trim() ?? "",
            UseDarkTheme = ToggleTheme.IsChecked == true,
            StartWithWindows = ToggleStartWithWindows.IsChecked == true
        });
    }

    private void ApplyTheme(bool useDark)
    {
        var palette = new PaletteHelper();
        var theme = palette.GetTheme();
        theme.SetBaseTheme(useDark ? BaseTheme.Dark : BaseTheme.Light);

        // Dois perfis: tema escuro = azul do log (título e botões); tema claro = roxo (DeepPurple)
        var primaryColor = useDark
            ? System.Windows.Media.Color.FromRgb(0x64, 0xB5, 0xF6)  // azul do log para tema escuro
            : System.Windows.Media.Color.FromRgb(0x7E, 0x57, 0xC2); // roxo para tema claro
        theme.SetPrimaryColor(primaryColor);

        palette.SetTheme(theme);

        if (useDark)
        {
            // Tema escuro: cores claras para o log e mesmo azul no título
            SetResourceBrush("TitleForegroundBrush", 0x64, 0xB5, 0xF6); // azul (título)
            SetResourceBrush(LogResourceInfo, 0x64, 0xB5, 0xF6);   // azul claro (padrão)
            SetResourceBrush(LogResourceSuccess, 0x81, 0xC7, 0x84); // verde claro (sucesso)
            SetResourceBrush(LogResourceError, 0xEF, 0x9A, 0x9A);   // vermelho claro (erro)
        }
        else
        {
            // Tema claro: tons normais do log; título roxo
            SetResourceBrush("TitleForegroundBrush", 0x7E, 0x57, 0xC2); // roxo (título)
            SetResourceBrush(LogResourceInfo, 0x19, 0x76, 0xD2);   // azul (padrão)
            SetResourceBrush(LogResourceSuccess, 0x38, 0x8E, 0x3C); // verde (sucesso)
            SetResourceBrush(LogResourceError, 0xC6, 0x28, 0x28);   // vermelho (erro)
        }
    }

    private static void SetResourceBrush(string key, byte r, byte g, byte b)
    {
        if (Application.Current.Resources.Contains(key))
            Application.Current.Resources[key] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(r, g, b));
    }

    private void ToggleTheme_Changed(object sender, RoutedEventArgs e)
    {
        ApplyTheme(ToggleTheme.IsChecked == true);
        SaveConfig();
    }

    private void ToggleStartWithWindows_Changed(object sender, RoutedEventArgs e)
    {
        var enable = ToggleStartWithWindows.IsChecked == true;
        if (!StartWithWindowsService.SetEnabled(enable))
            AppendLog("[ERRO] Não foi possível alterar 'Iniciar com o Windows'.", LogLevel.Error);
        SaveConfig();
    }

    private void BtnSelectUploadTomado_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Selecione a pasta UPLOAD NFS - Tomado (onde chegam PDF/XML de notas tomadas)",
            UseDescriptionForTitle = true
        };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            TxtUploadTomado.Text = dlg.SelectedPath;
            SaveConfig();
        }
    }

    private void BtnSelectUploadPrestado_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Selecione a pasta UPLOAD NFS - Prestado (onde chegam PDF/XML de notas prestadas)",
            UseDescriptionForTitle = true
        };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            TxtUploadPrestado.Text = dlg.SelectedPath;
            SaveConfig();
        }
    }

    private void BtnSelectDownload_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Selecione a pasta de DOWNLOAD na rede (ex: \\\\192.168.0.9\\clientes)",
            UseDescriptionForTitle = true
        };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            TxtDownload.Text = dlg.SelectedPath;
            SaveConfig();
        }
    }

    private void BtnApiUrlLock_Click(object sender, RoutedEventArgs e)
    {
        _apiUrlLocked = !_apiUrlLocked;
        TxtApiClientes.IsReadOnly = _apiUrlLocked;
        TxtApiClientes.IsEnabled = !_apiUrlLocked;
        IconApiUrlLock.Kind = _apiUrlLocked ? PackIconKind.Lock : PackIconKind.LockOpen;
        BtnApiUrlLock.ToolTip = _apiUrlLocked ? "Clique para permitir editar a URL" : "Clique para bloquear a edição";
    }

    private void BtnStart_Click(object sender, RoutedEventArgs e)
    {
        var pathTomado = TxtUploadTomado.Text?.Trim() ?? "";
        var pathPrestado = TxtUploadPrestado.Text?.Trim() ?? "";
        var download = TxtDownload.Text?.Trim() ?? "";

        var (okUp, errUp) = _configService.ValidateUploadPaths(pathTomado, pathPrestado);
        if (!okUp)
        {
            AppendLog($"[ERRO] {errUp}", LogLevel.Error);
            return;
        }

        var (okDown, errDown) = _configService.ValidateDownloadPath(download);
        if (!okDown)
        {
            AppendLog($"[ERRO] {errDown}", LogLevel.Error);
            return;
        }

        SaveConfig();
        _watcherTomado.Start(pathTomado);
        _watcherPrestado.Start(pathPrestado);
        BtnStart.IsEnabled = false;
        BtnStop.IsEnabled = true;
        StatusLed.Fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x4C, 0xAF, 0x50)); // verde
        StatusLed.ToolTip = "Monitoramento ativo";
        _trayBlinkOn = true;
        UpdateTrayIcon(monitoringActive: true);
        StartTrayBlinkTimer();
        AppendLog("[Sistema] Monitoramento iniciado. Aguardando arquivos...", LogLevel.Info);
    }

    private void BtnStop_Click(object sender, RoutedEventArgs e)
    {
        _watcherTomado.Stop();
        _watcherPrestado.Stop();
        BtnStart.IsEnabled = true;
        BtnStop.IsEnabled = false;
        StatusLed.Fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xC6, 0x28, 0x28)); // vermelho
        StatusLed.ToolTip = "Monitoramento parado";
        StopTrayBlinkTimer();
        UpdateTrayIcon(monitoringActive: false);
        AppendLog("[Sistema] Monitoramento parado.", LogLevel.Info);
    }

    private void Watcher_FileArrived(string fullPath, bool isFromTomadoFolder)
    {
        var ext = Path.GetExtension(fullPath).ToLowerInvariant();
        var tipo = ext == ".pdf" ? "PDF" : "XML";
        _dispatcher.Invoke(() => AppendLog($"[{tipo}] Arquivo recebido: {Path.GetFileName(fullPath)}", LogLevel.Info));

        if (ext == ".pdf")
            _matchService.ProcessPdf(fullPath, isFromTomadoFolder);
        else if (ext == ".xml")
            _matchService.ProcessXml(fullPath, isFromTomadoFolder);
    }

    private void MatchService_XmlProcessed(object? sender, (string XmlPath, NfseXmlData Data) e)
    {
        var config = _configService.Load();
        var download = "";

        if (!string.IsNullOrWhiteSpace(e.Data.Cnpj) && !string.IsNullOrWhiteSpace(config.ApiClientesBaseUrl))
        {
            var pastaRede = _clientesApi.GetPastaRedeByCnpjAsync(config.ApiClientesBaseUrl, e.Data.Cnpj).GetAwaiter().GetResult();
            if (!string.IsNullOrWhiteSpace(pastaRede))
                download = pastaRede.Trim();
            else
            {
                _dispatcher.Invoke(() => AppendLog($"[ERRO] Cliente não cadastrado no DCTF — CNPJ: {e.Data.Cnpj}. Cadastre e defina a pasta de rede.", LogLevel.Error));
                return;
            }
        }

        if (string.IsNullOrEmpty(download))
            _dispatcher.Invoke(() => download = TxtDownload.Text?.Trim() ?? "");

        if (string.IsNullOrEmpty(download))
        {
            _dispatcher.Invoke(() => AppendLog("[ERRO] Pasta DOWNLOAD não configurada. Configure a pasta na tela.", LogLevel.Error));
            return;
        }
        var ok = _copyService.CopyXmlOnly(download, e.XmlPath, e.Data);
        if (!ok)
            _dispatcher.Invoke(() => AppendLog($"[ERRO] Falha ao copiar XML para rede — {e.Data.Chave}", LogLevel.Error));
    }

    private void MatchService_PdfProcessed(object? sender, (string PdfPath, NfsePdfData Data, bool IsFromTomadoFolder) e)
    {
        var config = _configService.Load();
        var download = "";

        if (!string.IsNullOrWhiteSpace(e.Data.Cnpj) && !string.IsNullOrWhiteSpace(config.ApiClientesBaseUrl))
        {
            var pastaRede = _clientesApi.GetPastaRedeByCnpjAsync(config.ApiClientesBaseUrl, e.Data.Cnpj).GetAwaiter().GetResult();
            if (!string.IsNullOrWhiteSpace(pastaRede))
                download = pastaRede.Trim();
            else
            {
                _dispatcher.Invoke(() => AppendLog($"[ERRO] Cliente não cadastrado no DCTF — CNPJ: {e.Data.Cnpj}. Cadastre e defina a pasta de rede.", LogLevel.Error));
                return;
            }
        }

        if (string.IsNullOrEmpty(download))
            _dispatcher.Invoke(() => download = TxtDownload.Text?.Trim() ?? "");

        if (string.IsNullOrEmpty(download))
        {
            _dispatcher.Invoke(() => AppendLog("[ERRO] Pasta DOWNLOAD não configurada. Configure a pasta na tela.", LogLevel.Error));
            return;
        }
        var ok = _copyService.CopyPdfOnly(download, e.PdfPath, e.Data, e.IsFromTomadoFolder);
        if (!ok)
            _dispatcher.Invoke(() => AppendLog($"[ERRO] Falha ao copiar PDF para rede — {e.Data.Chave}", LogLevel.Error));
    }

    private void AppendLog(string message, LogLevel level)
    {
        _dispatcher.Invoke(() =>
        {
            var timestamp = DateTime.Now.ToString("HH:mm:ss");
            var line = $"[{timestamp}] {message}";
            var resourceKey = level switch
            {
                LogLevel.Error => LogResourceError,
                LogLevel.Success => LogResourceSuccess,
                _ => LogResourceInfo
            };
            var item = new System.Windows.Controls.ListBoxItem { Content = line };
            item.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, resourceKey);
            LogList.Items.Add(item);
            LogList.ScrollIntoView(item);
        });
    }

    private void LogList_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var listBox = (System.Windows.Controls.ListBox)sender;
        var element = e.OriginalSource as System.Windows.DependencyObject;
        if (element == null) return;

        var item = FindVisualAncestor<System.Windows.Controls.ListBoxItem>(element);
        if (item?.Content is not string line) return;

        var toCopy = ExtractPathFromLogLine(line) ?? line;
        try
        {
            System.Windows.Clipboard.SetText(toCopy);
            // Feedback sutil: altera temporariamente o tooltip do item
            var origTooltip = item.ToolTip;
            item.ToolTip = "Copiado!";
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            timer.Tick += (_, _) => { item.ToolTip = origTooltip; timer.Stop(); };
            timer.Start();
        }
        catch
        {
            // clipboard pode falhar
        }
    }

    private static T? FindVisualAncestor<T>(System.Windows.DependencyObject? obj) where T : System.Windows.DependencyObject
    {
        while (obj != null)
        {
            if (obj is T t) return t;
            obj = System.Windows.Media.VisualTreeHelper.GetParent(obj);
        }
        return null;
    }

    /// <summary>Extrai o caminho de uma linha de log (após "→ " ou "rede: ") ou retorna null.</summary>
    private static string? ExtractPathFromLogLine(string line)
    {
        var arrowIdx = line.IndexOf("→ ", StringComparison.Ordinal);
        if (arrowIdx >= 0)
        {
            var path = line[(arrowIdx + 2)..].Trim();
            if (!string.IsNullOrEmpty(path)) return path;
        }
        var redeIdx = line.IndexOf("rede: ", StringComparison.OrdinalIgnoreCase);
        if (redeIdx >= 0)
        {
            var path = line[(redeIdx + 6)..].Trim();
            if (!string.IsNullOrEmpty(path)) return path;
        }
        return null;
    }

    private void BtnClearLog_Click(object sender, RoutedEventArgs e)
    {
        LogList.Items.Clear();
    }

    private void BtnCopyLog_Click(object sender, RoutedEventArgs e)
    {
        var lines = new System.Collections.Generic.List<string>();
        foreach (var item in LogList.Items)
        {
            if (item is System.Windows.Controls.ListBoxItem lbItem && lbItem.Content is string text)
                lines.Add(text);
            else if (item is string s)
                lines.Add(s);
        }
        var fullLog = string.Join(Environment.NewLine, lines);
        if (string.IsNullOrEmpty(fullLog))
        {
            try { System.Windows.Clipboard.SetText("(log vazio)"); } catch { }
            return;
        }
        try
        {
            System.Windows.Clipboard.SetText(fullLog);
        }
        catch
        {
            // clipboard pode falhar em alguns ambientes
        }
    }
}
