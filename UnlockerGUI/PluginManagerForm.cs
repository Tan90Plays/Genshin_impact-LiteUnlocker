using System.Drawing;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;

namespace UnlockerGUI;

internal sealed record InstalledPlugin(string Folder, string Name, string Dll, string ConfigPath, bool Enabled)
{
    internal string DllPath => Path.Combine(Folder, Dll) + (Enabled ? "" : ".disabled");
}

internal sealed class PluginManagerControl : UserControl
{
    private static readonly string OrderPath = Path.Combine(Program.RuntimeDir, "plugin-order.json");
    private readonly FlowLayoutPanel _cards = new() {
        Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true,
        FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(10)
    };
    private readonly Label _status = new() { Dock = DockStyle.Bottom, Height = 30, Padding = new Padding(16, 7, 0, 0) };

    internal PluginManagerControl()
    {
        BackColor = Color.FromArgb(241, 250, 246);
        var toolbar = new TableLayoutPanel { Dock = DockStyle.Top, Height = 60, ColumnCount = 4, RowCount = 1, Padding = new Padding(10, 8, 10, 8) };
        for (int i = 0; i < 4; i++) toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        AddToolbarButton(toolbar, "刷新插件列表", RefreshList, 0);
        AddToolbarButton(toolbar, "添加 DLL", AddDll, 1);
        AddToolbarButton(toolbar, "导入插件目录", ImportFolder, 2);
        AddToolbarButton(toolbar, "打开 Plugins 文件夹", OpenFolder, 3);
        Controls.Add(_cards);
        Controls.Add(_status);
        Controls.Add(toolbar);
        _cards.Resize += (_, _) => SizeCards();
        RefreshList();
    }

    private void AddToolbarButton(TableLayoutPanel toolbar, string label, Action action, int column)
    {
        var button = new Button { Text = label, Dock = DockStyle.Fill, Margin = new Padding(5), BackColor = Color.White };
        button.Click += (_, _) => { try { action(); } catch (Exception ex) { ShowError(ex.Message); } };
        toolbar.Controls.Add(button, column, 0);
    }

    private void ShowError(string message)
    { _status.Text = message; _status.ForeColor = Color.FromArgb(185, 28, 28); }

    private static string? Metadata(string path, string key)
    {
        if (!File.Exists(path)) return null;
        bool general = false;
        foreach (string raw in File.ReadLines(path, Encoding.UTF8))
        {
            string line = raw.Trim().TrimStart('\uFEFF');
            if (line.StartsWith('[') && line.EndsWith(']'))
            { general = line.Equals("[General]", StringComparison.OrdinalIgnoreCase); continue; }
            if (!general) continue;
            int equal = line.IndexOf('=');
            if (equal > 0 && line[..equal].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                return line[(equal + 1)..].Trim();
        }
        return null;
    }

    private static InstalledPlugin? ReadPlugin(string folder)
    {
        string config = Path.Combine(folder, "config.ini");
        string? dll = Metadata(config, "File");
        if (string.IsNullOrWhiteSpace(dll))
            dll = Directory.EnumerateFiles(folder, "*.dll").Select(Path.GetFileName).FirstOrDefault()
                ?? Directory.EnumerateFiles(folder, "*.dll.disabled").Select(Path.GetFileName).FirstOrDefault()?
                    .Replace(".disabled", "", StringComparison.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(dll) || Path.GetFileName(dll) != dll) return null;
        bool enabled = File.Exists(Path.Combine(folder, dll));
        if (!enabled && !File.Exists(Path.Combine(folder, dll + ".disabled"))) return null;
        return new InstalledPlugin(folder, Metadata(config, "Name") ?? Path.GetFileName(folder), dll, config, enabled);
    }

    private static Dictionary<string, int> ReadOrder()
    {
        var positions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(OrderPath)) return positions;
        try
        {
            string[]? ids = JsonSerializer.Deserialize<string[]>(File.ReadAllText(OrderPath, Encoding.UTF8));
            if (ids is null) return positions;
            foreach (string id in ids)
                if (!string.IsNullOrWhiteSpace(id) && !positions.ContainsKey(id))
                    positions.Add(id, positions.Count);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            positions.Clear();
        }
        return positions;
    }

    private static void SaveOrder(IReadOnlyList<string> ids)
    {
        Directory.CreateDirectory(Program.RuntimeDir);
        string temp = OrderPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(ids), new UTF8Encoding(false));
            File.Move(temp, OrderPath, true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    internal void RefreshList()
    {
        Directory.CreateDirectory(Program.PluginsDir);
        var order = ReadOrder();
        _cards.SuspendLayout();
        try
        {
            _cards.Controls.Clear();
            var plugins = Directory.EnumerateDirectories(Program.PluginsDir)
                .OrderBy(path => order.TryGetValue(Path.GetFileName(path), out int position) ? position : int.MaxValue)
                .ThenBy(path => Path.GetFileName(path).Equals("LiteUnlockerMain", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(path => path, StringComparer.OrdinalIgnoreCase)
                .Select(ReadPlugin).OfType<InstalledPlugin>().ToArray();
            for (int i = 0; i < plugins.Length; i++) _cards.Controls.Add(CreateCard(plugins[i], i, plugins.Length));
            SizeCards();
        }
        finally { _cards.ResumeLayout(); }
        _status.ForeColor = Color.FromArgb(30, 92, 76);
        _status.Text = $"已安装 {_cards.Controls.Count} 个插件。启停和新导入在下次启动游戏时生效。";
    }

    private Panel CreateCard(InstalledPlugin plugin, int index, int count)
    {
        var card = new Panel { Height = 160, Width = 240, BackColor = Color.White,
            Margin = new Padding(6), Padding = new Padding(12), Tag = plugin };
        var title = new Label { Text = plugin.Name, Left = 12, Top = 12, Width = 216, Height = 29,
            Font = new Font(Font, FontStyle.Bold), AutoEllipsis = true };
        var status = new Label { Text = plugin.Enabled ? "已启用" : "已禁用", Left = 12, Top = 46, Width = 102, Height = 24,
            ForeColor = plugin.Enabled ? Color.FromArgb(21, 128, 61) : Color.Gray };
        var previous = new Button { Text = "前移", Top = 42, Width = 50, Height = 27, Enabled = index > 0 };
        previous.Click += (_, _) => Run(() => MoveCard(plugin, -1));
        var next = new Button { Text = "后移", Top = 42, Width = 50, Height = 27, Enabled = index < count - 1 };
        next.Click += (_, _) => Run(() => MoveCard(plugin, 1));
        var file = new Label { Text = plugin.Dll, Left = 12, Top = 77, Width = 216, Height = 22,
            ForeColor = Color.DimGray, AutoEllipsis = true };
        var toggle = new Button { Text = plugin.Enabled ? "禁用" : "启用", Left = 12, Top = 111, Width = 91, Height = 33 };
        toggle.Click += (_, _) => Run(() => Toggle(plugin));
        var config = new Button { Text = "配置…", Left = 137, Top = 111, Width = 91, Height = 33 };
        config.Click += (_, _) => Run(() => Edit(plugin));
        card.Controls.AddRange([title, status, previous, next, file, toggle, config]);
        card.Resize += (_, _) => {
            title.Width = card.ClientSize.Width - 24;
            previous.Left = card.ClientSize.Width - 116;
            next.Left = card.ClientSize.Width - 62;
            status.Width = previous.Left - status.Left - 4;
            file.Width = card.ClientSize.Width - 24;
            config.Left = card.ClientSize.Width - config.Width - 12;
        };
        previous.Left = card.ClientSize.Width - 116;
        next.Left = card.ClientSize.Width - 62;
        return card;
    }

    private void SizeCards()
    {
        int available = _cards.ClientSize.Width - _cards.Padding.Horizontal
            - SystemInformation.VerticalScrollBarWidth - 48 - 8;
        int width = Math.Max(205, available / 4);
        foreach (Control card in _cards.Controls) card.Width = width;
    }

    private void Run(Action action)
    { try { action(); } catch (Exception ex) { ShowError(ex.Message); } }

    private void MoveCard(InstalledPlugin plugin, int direction)
    {
        var ids = _cards.Controls.Cast<Control>()
            .Select(card => Path.GetFileName(((InstalledPlugin)card.Tag!).Folder)).ToList();
        int index = ids.FindIndex(id => id.Equals(Path.GetFileName(plugin.Folder), StringComparison.OrdinalIgnoreCase));
        int destination = index + direction;
        if (index < 0 || destination < 0 || destination >= ids.Count) return;
        (ids[index], ids[destination]) = (ids[destination], ids[index]);
        SaveOrder(ids);
        RefreshList();
    }

    private void Toggle(InstalledPlugin plugin)
    {
        string target = Path.Combine(plugin.Folder, plugin.Dll) + (plugin.Enabled ? ".disabled" : "");
        if (File.Exists(target)) throw new IOException("目标文件已存在，请先处理重复 DLL。");
        File.Move(plugin.DllPath, target);
        RefreshList();
    }

    private void Edit(InstalledPlugin plugin)
    {
        if (!File.Exists(plugin.ConfigPath))
            File.WriteAllText(plugin.ConfigPath, $"[General]\r\nName = {plugin.Name}\r\nFile = {plugin.Dll}\r\n", new UTF8Encoding(false));
        using var editor = new PluginConfigForm(plugin);
        editor.ShowDialog(FindForm());
        RefreshList();
    }

    private void AddDll()
    {
        using var picker = new OpenFileDialog { Filter = "插件 DLL (*.dll)|*.dll", Title = "选择插件 DLL" };
        if (picker.ShowDialog(FindForm()) != DialogResult.OK) return;
        string dllName = Path.GetFileName(picker.FileName);
        string sourceConfig = Path.Combine(Path.GetDirectoryName(picker.FileName)!, "config.ini");
        string? declared = Metadata(sourceConfig, "File");
        if (!string.IsNullOrWhiteSpace(declared) && !declared.Equals(dllName, StringComparison.OrdinalIgnoreCase))
            throw new IOException("所选 DLL 与 config.ini 的 File 不一致，请导入完整插件目录。");
        string destination = Path.Combine(Program.PluginsDir, Path.GetFileNameWithoutExtension(dllName));
        if (Directory.Exists(destination)) throw new IOException("同名插件目录已存在。");
        Directory.CreateDirectory(destination);
        File.Copy(picker.FileName, Path.Combine(destination, dllName));
        if (File.Exists(sourceConfig)) File.Copy(sourceConfig, Path.Combine(destination, "config.ini"));
        else File.WriteAllText(Path.Combine(destination, "config.ini"),
            $"[General]\r\nName = {Path.GetFileNameWithoutExtension(dllName)}\r\nFile = {dllName}\r\n", new UTF8Encoding(false));
        RefreshList();
    }

    private void ImportFolder()
    {
        using var picker = new FolderBrowserDialog { Description = "选择包含 config.ini 和插件 DLL 的目录" };
        if (picker.ShowDialog(FindForm()) != DialogResult.OK) return;
        string source = picker.SelectedPath;
        string? dll = Metadata(Path.Combine(source, "config.ini"), "File");
        if (string.IsNullOrWhiteSpace(dll) || Path.GetFileName(dll) != dll || !File.Exists(Path.Combine(source, dll)))
            throw new IOException("插件目录缺少有效的 config.ini / DLL。");
        string destination = Path.Combine(Program.PluginsDir, Path.GetFileName(source));
        if (Directory.Exists(destination)) throw new IOException("同名插件目录已存在。");
        Directory.CreateDirectory(destination);
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string target = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
        RefreshList();
    }

    private void OpenFolder()
    {
        Process.Start(new ProcessStartInfo { FileName = Program.PluginsDir, UseShellExecute = true });
    }
}

internal sealed class PluginConfigForm : Form
{
    private readonly InstalledPlugin _plugin;
    private readonly Dictionary<string, Func<string>> _inputs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _original = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _types = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Control> _inputControls = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _dependencies = new(StringComparer.OrdinalIgnoreCase);

    internal PluginConfigForm(InstalledPlugin plugin)
    {
        _plugin = plugin;
        Text = plugin.Name + " · 配置";
        ClientSize = new Size(1120, 660);
        MinimumSize = new Size(1080, 570);
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Microsoft YaHei UI", 9F);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty, Padding = Padding.Empty };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        Controls.Add(layout);
        var options = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true,
            FlowDirection = FlowDirection.LeftToRight, WrapContents = true, Padding = new Padding(10), Margin = Padding.Empty };
        layout.Controls.Add(options, 0, 0);
        foreach (var item in ReadOptions(plugin.ConfigPath))
        {
            _original[item.Section] = item.Value;
            _types[item.Section] = item.Type;
            if (item.DependsOn.Length > 0) _dependencies[item.Section] = item.DependsOn;
            var card = new Panel { Width = 240, Height = 82, Margin = new Padding(6), BackColor = Color.White };
            var label = new Label { Text = item.Name, Left = 11, Top = 9, Width = 216, Height = 25, AutoEllipsis = true };
            card.Controls.Add(label);
            Control inputControl;
            if (item.Type.Equals("bool", StringComparison.OrdinalIgnoreCase) || item.Type.Equals("boolean", StringComparison.OrdinalIgnoreCase))
            {
                var check = new CheckBox { Checked = item.Value is "1" or "true" or "True", Left = 13, Top = 42, Width = 220, Text = "启用" };
                card.Controls.Add(check);
                _inputs[item.Section] = () => check.Checked ? "1" : "0";
                inputControl = check;
            }
            else
            {
                (inputControl, _inputs[item.Section]) = PluginOptionInput.Create(
                    item.Section, item.Name, item.Type, item.Value, item.Editor, item.Choices, item.Options);
                inputControl.Left = 12;
                inputControl.Top = 40;
                inputControl.Width = 230;
                card.Controls.Add(inputControl);
            }
            card.Resize += (_, _) => {
                label.Width = card.ClientSize.Width - 23;
                inputControl.Width = card.ClientSize.Width - 25;
            };
            _inputControls[item.Section] = inputControl;
            options.Controls.Add(card);
        }
        foreach (var dependency in _dependencies)
        {
            if (!_inputControls.TryGetValue(dependency.Value, out Control? source) ||
                !_inputControls.TryGetValue(dependency.Key, out Control? target) ||
                source is not PluginMultiChoiceInput multi || target is not PluginSingleChoiceInput single)
                continue;
            multi.SelectionChanged += (_, _) => single.Restrict(multi.SelectedValues);
            single.Restrict(multi.SelectedValues, preserveInvalid: true);
        }
        void SizeOptionCards()
        {
            int available = options.ClientSize.Width - options.Padding.Horizontal
                - SystemInformation.VerticalScrollBarWidth - 48 - 8;
            int width = Math.Max(205, available / 4);
            foreach (Control card in options.Controls) card.Width = width;
        }
        options.Resize += (_, _) => SizeOptionCards();
        SizeOptionCards();
        var footer = new Panel { Dock = DockStyle.Fill, Height = 54, Margin = Padding.Empty, BackColor = Color.FromArgb(241, 250, 246) };
        var save = new Button { Text = "保存配置", Width = 130, Height = 35, Top = 9, Left = 970 };
        save.Click += (_, _) => Save();
        footer.Controls.Add(save);
        footer.Resize += (_, _) => save.Left = footer.ClientSize.Width - save.Width - 20;
        layout.Controls.Add(footer, 0, 1);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            Save();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private static IEnumerable<(string Section, string Name, string Type, string Value,
        string Editor, string Choices, string Options, string DependsOn)> ReadOptions(string path)
    {
        const string elementChoices = "Pyro:火|Electro:雷|Hydro:水|Cryo:冰";
        bool mainPlugin = string.Equals(Path.GetFileName(Path.GetDirectoryName(path)),
            "LiteUnlockerMain", StringComparison.OrdinalIgnoreCase);
        string section = "", name = "", type = "string", value = "", editor = "", choices = "", options = "", dependsOn = "";
        bool hasValue = false;
        foreach (string raw in File.ReadLines(path, Encoding.UTF8).Append("[End]"))
        {
            string line = raw.Trim().TrimStart('\uFEFF');
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                if (section.Length > 0 && !section.Equals("General", StringComparison.OrdinalIgnoreCase) &&
                    !(mainPlugin && section.Equals("GamePath", StringComparison.OrdinalIgnoreCase)) && hasValue)
                {
                    string displayName = name.Length > 0 ? name : section;
                    if (section.Equals("CraftKey", StringComparison.OrdinalIgnoreCase)) displayName = "合成快捷键";
                    if (section.Equals("AutoCookKey", StringComparison.OrdinalIgnoreCase)) displayName = "烹饪快捷键";
                    // Existing manually imported Chasca configs have no editor metadata.
                    if (editor.Length == 0 && section.Equals("ChascaExpectedElements", StringComparison.OrdinalIgnoreCase))
                        editor = "multi-select";
                    if (editor.Length == 0 && (section.Equals("ChascaSlot02Element", StringComparison.OrdinalIgnoreCase) ||
                        section.Equals("ChascaSlot03Element", StringComparison.OrdinalIgnoreCase)))
                        editor = "select";
                    if (editor.Length > 0 && choices.Length == 0 && options.Length == 0 && section.StartsWith("Chasca", StringComparison.OrdinalIgnoreCase))
                        choices = elementChoices;
                    if (dependsOn.Length == 0 && editor.Equals("select", StringComparison.OrdinalIgnoreCase) &&
                        (section.Equals("ChascaSlot02Element", StringComparison.OrdinalIgnoreCase) ||
                         section.Equals("ChascaSlot03Element", StringComparison.OrdinalIgnoreCase)))
                        dependsOn = "ChascaExpectedElements";
                    yield return (section, displayName, type, value, editor, choices, options, dependsOn);
                }
                section = line[1..^1].Trim(); name = ""; type = "string"; value = "";
                editor = ""; choices = ""; options = ""; dependsOn = ""; hasValue = false;
                continue;
            }
            int equal = line.IndexOf('=');
            if (equal <= 0) continue;
            string key = line[..equal].Trim(), parsed = line[(equal + 1)..].Trim();
            if (key.Equals("Name", StringComparison.OrdinalIgnoreCase)) name = parsed;
            else if (key.Equals("Type", StringComparison.OrdinalIgnoreCase)) type = parsed;
            else if (key.Equals("Value", StringComparison.OrdinalIgnoreCase)) { value = parsed; hasValue = true; }
            else if (key.Equals("Editor", StringComparison.OrdinalIgnoreCase)) editor = parsed;
            else if (key.Equals("Choices", StringComparison.OrdinalIgnoreCase)) choices = parsed;
            else if (key.Equals("Options", StringComparison.OrdinalIgnoreCase)) options = parsed;
            else if (key.Equals("DependsOn", StringComparison.OrdinalIgnoreCase)) dependsOn = parsed;
        }
    }

    private void Save()
    {
        try
        {
            foreach (var input in _inputControls)
                if (input.Value is PluginMultiChoiceInput multi && multi.SelectedValues.Count == 0)
                    throw new FormatException($"{input.Key} 至少需要勾选一个选项。");
            foreach (var dependency in _dependencies)
            {
                if (!_inputControls.TryGetValue(dependency.Value, out Control? source) || source is not PluginMultiChoiceInput multi)
                    continue;
                string selected = _inputs[dependency.Key]();
                if (!multi.SelectedValues.Contains(selected, StringComparer.OrdinalIgnoreCase))
                    throw new FormatException($"{dependency.Key} 必须属于 {dependency.Value} 已勾选的选项。");
            }
            var changes = _inputs.Select(pair => new KeyValuePair<string, string>(pair.Key, pair.Value()))
                .Where(pair => !_original.TryGetValue(pair.Key, out string? old) || old != pair.Value)
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
            foreach (var pair in changes)
            {
                string type = _types[pair.Key];
                if ((type.Equals("int", StringComparison.OrdinalIgnoreCase) || type.Equals("integer", StringComparison.OrdinalIgnoreCase)) &&
                    !int.TryParse(pair.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
                    throw new FormatException($"{pair.Key} 需要整数。");
                if ((type.Equals("float", StringComparison.OrdinalIgnoreCase) || type.Equals("number", StringComparison.OrdinalIgnoreCase)) &&
                    (!double.TryParse(pair.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) || !double.IsFinite(number)))
                    throw new FormatException($"{pair.Key} 需要有效数字。");
            }
            PluginCatalog.SaveValues(_plugin.ConfigPath, changes);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "保存配置失败", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}
