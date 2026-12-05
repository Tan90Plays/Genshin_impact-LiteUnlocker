using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;

namespace UnlockerGUI;

internal static class Program
{
    private static readonly string ExecutableDir = AppContext.BaseDirectory.TrimEnd(
        Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    internal static readonly bool PortableMode = Directory.Exists(Path.Combine(ExecutableDir, "Plugins"));
    internal static readonly string RuntimeDir = PortableMode ? ExecutableDir : Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "LiteUnlocker", "runtime");
    internal static readonly string PluginsDir = Path.Combine(RuntimeDir, "Plugins");
    internal static readonly string MainConfigPath = Path.Combine(PluginsDir, "LiteUnlockerMain", "config.ini");
    internal static readonly string LauncherPath = Path.Combine(RuntimeDir, "Launcher.dll");
    private static readonly string SettingsPath = Path.Combine(RuntimeDir, "launcher.json");

    [STAThread]
    private static void Main()
    {
        try
        {
            EnsureBundledRuntime();
            NativeLibrary.SetDllImportResolver(Assembly.GetExecutingAssembly(),
                (libraryName, _, _) => string.Equals(libraryName, "Launcher.dll", StringComparison.OrdinalIgnoreCase)
                    ? NativeLibrary.Load(LauncherPath) : IntPtr.Zero);
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.Run(new MainForm());
        }
        catch (Exception ex)
        {
            try
            {
                Directory.CreateDirectory(RuntimeDir);
                File.AppendAllText(Path.Combine(RuntimeDir, "launcher-error.log"),
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\r\n", new UTF8Encoding(false));
            }
            catch { }
            MessageBox.Show(ex.ToString(), "启动器错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static void EnsureBundledRuntime()
    {
        Directory.CreateDirectory(RuntimeDir);
        Directory.CreateDirectory(PluginsDir);
        string? legacy = LegacyConfigPath();
        bool previousVersion = legacy is not null || Directory.Exists(Path.GetDirectoryName(MainConfigPath)!);
        if (!PortableMode) PluginCatalog.ArchivePreviouslyBundled(previousVersion);
        ExtractResource("Bundled.Launcher.dll", LauncherPath);
        PluginCatalog.EnsureMain(legacy);
        if (!File.Exists(SettingsPath) && legacy is not null)
        {
            string gamePath = PluginCatalog.ReadValues(legacy).GetValueOrDefault("GamePath", "");
            if (gamePath.Length > 0) SaveGamePath(gamePath);
        }
        PluginCatalog.ArchiveLegacyRootFiles();
    }

    internal static void ExtractResource(string resourceName, string targetPath)
    {
        using Stream input = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"缺少内嵌资源：{resourceName}");
        using var buffer = new MemoryStream();
        input.CopyTo(buffer);
        byte[] bytes = buffer.ToArray();
        if (File.Exists(targetPath) && File.ReadAllBytes(targetPath).SequenceEqual(bytes)) return;
        string temp = targetPath + ".tmp";
        File.WriteAllBytes(temp, bytes);
        File.Move(temp, targetPath, true);
    }

    internal static string LoadGamePath()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                using var document = JsonDocument.Parse(File.ReadAllText(SettingsPath));
                return document.RootElement.TryGetProperty("GamePath", out var value) ? value.GetString() ?? "" : "";
            }
            string path = PluginCatalog.ReadValues(MainConfigPath).GetValueOrDefault("GamePath", "");
            if (path.Length > 0) return path;
            return PluginCatalog.ReadValues(LegacyConfigPath() ?? "").GetValueOrDefault("GamePath", "");
        }
        catch { return ""; }
    }

    internal static void SaveGamePath(string path)
    {
        string temp = SettingsPath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(new { GamePath = path }), new UTF8Encoding(false));
        File.Move(temp, SettingsPath, true);
    }

    private static string? LegacyConfigPath()
    {
        string root = Path.Combine(PluginsDir, "config.ini");
        if (File.Exists(root)) return root;
        string localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return new[] { "LiteUnlockerV1.0.3", "LiteUnlockerV1.0.2" }
            .Select(version => Path.Combine(localData, version, "runtime", "Plugins", "config.ini"))
            .FirstOrDefault(File.Exists);
    }
}

internal sealed class MainForm : Form
{
    [DllImport("Launcher.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
    private static extern int LaunchGameAndInject(string gamePath, string dllPath,
        string commandLineArgs, StringBuilder errorMessage, int errorMessageSize);

    private readonly TextBox _gamePath = new();
    private readonly Button _launch = new();
    private readonly Label _status = new();
    private readonly System.Windows.Forms.Timer _monitor = new() { Interval = 1500 };
    private Process? _gameProcess;
    private bool _starting;

    internal MainForm()
    {
        Text = "LiteUnlocker 插件启动器";
        ClientSize = new Size(1120, 760);
        MinimumSize = new Size(980, 620);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(241, 250, 246);
        Font = new Font("Microsoft YaHei UI", 9F);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Margin = Padding.Empty, Padding = Padding.Empty };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 75));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 106));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        Controls.Add(layout);

        var header = new Panel { Dock = DockStyle.Fill, Height = 75, Margin = Padding.Empty, BackColor = Color.FromArgb(20, 83, 72) };
        header.Controls.Add(new Label {
            Text = "LiteUnlocker 插件启动器", Left = 22, Top = 14, Width = 650, Height = 37,
            Font = new Font("Microsoft YaHei UI", 17F, FontStyle.Bold), ForeColor = Color.White
        });
        header.Controls.Add(new Label {
            Text = "主插件已安装，可在下方配置。", Left = 24, Top = 49, Width = 650, Height = 20,
            ForeColor = Color.FromArgb(204, 251, 241)
        });
        layout.Controls.Add(header, 0, 0);

        var pathPanel = new Panel { Dock = DockStyle.Fill, Height = 106, Margin = Padding.Empty, BackColor = Color.White };
        pathPanel.Controls.Add(new Label { Text = "游戏程序", Left = 22, Top = 16, Width = 110, Height = 24,
            Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold) });
        _gamePath.SetBounds(22, 47, 760, 32);
        _gamePath.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _gamePath.Text = Program.LoadGamePath();
        _gamePath.Leave += (_, _) => SavePath();
        pathPanel.Controls.Add(_gamePath);
        var browse = new Button { Text = "浏览…", Width = 100, Height = 33, Top = 46,
            Left = 790, Anchor = AnchorStyles.Top | AnchorStyles.Right };
        browse.Click += (_, _) => BrowseGame();
        pathPanel.Controls.Add(browse);
        _launch.Text = "启动游戏";
        _launch.SetBounds(900, 43, 190, 40);
        _launch.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _launch.BackColor = Color.FromArgb(21, 128, 95);
        _launch.ForeColor = Color.White;
        _launch.FlatStyle = FlatStyle.Flat;
        _launch.Click += async (_, _) => await StartOrStop();
        pathPanel.Controls.Add(_launch);
        pathPanel.Resize += (_, _) => {
            _gamePath.Width = Math.Max(280, pathPanel.ClientSize.Width - 360);
            browse.Left = pathPanel.ClientSize.Width - 330;
            _launch.Left = pathPanel.ClientSize.Width - 215;
        };
        layout.Controls.Add(pathPanel, 0, 1);

        _status.Dock = DockStyle.Fill;
        _status.Margin = Padding.Empty;
        _status.Height = 38;
        _status.Padding = new Padding(22, 10, 0, 0);
        _status.Text = "就绪。插件启停将在下次启动游戏时生效。";
        _status.BackColor = Color.White;
        layout.Controls.Add(_status, 0, 3);
        layout.Controls.Add(new PluginManagerControl { Dock = DockStyle.Fill, Margin = Padding.Empty }, 0, 2);

        _monitor.Tick += (_, _) => CheckGameState();
        FormClosed += (_, _) => _monitor.Stop();
        DetectExistingGame();
    }

    private void SavePath()
    {
        try { Program.SaveGamePath(_gamePath.Text.Trim()); }
        catch (Exception ex) { SetStatus($"保存游戏路径失败：{ex.Message}", true); }
    }

    private void BrowseGame()
    {
        using var picker = new OpenFileDialog { Title = "选择游戏主程序", Filter = "游戏程序 (*.exe)|*.exe" };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        _gamePath.Text = picker.FileName;
        SavePath();
        DetectExistingGame();
    }

    private async Task StartOrStop()
    {
        if (_starting) return;
        if (LiveProcess() is { } running) { StopGame(running); return; }
        string gamePath = _gamePath.Text.Trim();
        if (!File.Exists(gamePath)) { SetStatus("请选择有效的游戏 EXE。", true); return; }
        SavePath();
        if (FindGameProcess(gamePath, DateTime.MinValue) is { } existing)
        { _gameProcess = existing; SetRunning("检测到游戏已在运行。"); return; }

        _starting = true;
        _launch.Enabled = false;
        SetStatus("正在启动并注入已启用的插件…");
        DateTime launchTime = DateTime.Now.AddSeconds(-2);
        try
        {
            var result = await Task.Run(() => {
                var message = new StringBuilder(512);
                int code = LaunchGameAndInject(gamePath, "", "", message, message.Capacity);
                return (code, message: message.ToString());
            });
            if (result.code != 0) { SetStatus($"启动失败（{result.code}）：{result.message}", true); return; }
            _gameProcess = FindGameProcess(gamePath, launchTime);
            _monitor.Start();
            SetRunning("游戏已启动。");
        }
        catch (Exception ex) { SetStatus($"启动失败：{ex.Message}", true); }
        finally { _starting = false; _launch.Enabled = true; }
    }

    private void StopGame(Process process)
    {
        try
        {
            SetStatus("正在关闭游戏…");
            if (!process.CloseMainWindow() || !process.WaitForExit(3000))
            { process.Kill(entireProcessTree: true); process.WaitForExit(5000); }
            _gameProcess = null;
            _monitor.Stop();
            _launch.Text = "启动游戏";
            SetStatus("游戏已关闭。");
        }
        catch (Exception ex) { SetStatus($"关闭游戏失败：{ex.Message}", true); }
    }

    private void DetectExistingGame()
    {
        if (!File.Exists(_gamePath.Text.Trim())) return;
        _gameProcess = FindGameProcess(_gamePath.Text.Trim(), DateTime.MinValue);
        if (_gameProcess is not null) { _monitor.Start(); SetRunning("检测到游戏已在运行。"); }
    }

    private void CheckGameState()
    {
        if (LiveProcess() is not null) return;
        _monitor.Stop(); _launch.Text = "启动游戏"; SetStatus("游戏已退出。");
    }

    private Process? LiveProcess()
    {
        try { if (_gameProcess is not null && !_gameProcess.HasExited) return _gameProcess; }
        catch { }
        _gameProcess = null;
        return null;
    }

    private static Process? FindGameProcess(string path, DateTime notBefore)
    {
        Process? fallback = null;
        foreach (Process process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path)))
        {
            try
            {
                if (process.HasExited || process.StartTime < notBefore) continue;
                fallback ??= process;
                if (string.Equals(process.MainModule?.FileName, path, StringComparison.OrdinalIgnoreCase)) return process;
            }
            catch { }
        }
        return fallback;
    }

    private void SetRunning(string message)
    { _launch.Text = "关闭游戏"; SetStatus(message); }

    private void SetStatus(string message, bool error = false)
    {
        _status.Text = message;
        _status.ForeColor = error ? Color.FromArgb(185, 28, 28) : Color.FromArgb(21, 128, 61);
    }
}
