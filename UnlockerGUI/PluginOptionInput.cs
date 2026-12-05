using System.Globalization;
using System.Text.Json;
using System.Windows.Forms;

namespace UnlockerGUI;

internal sealed record PluginValueChoice(string Value, string Label)
{
    public override string ToString() => Label;
}

internal sealed class PluginMultiChoiceInput : Panel
{
    private readonly List<(string Value, CheckBox Box)> _choices = [];
    internal event EventHandler? SelectionChanged;

    internal PluginMultiChoiceInput(string value, IReadOnlyList<PluginValueChoice> choices)
    {
        Height = 29;
        var selected = value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var all = choices.ToList();
        foreach (var unknown in selected.Where(value => all.All(choice => !choice.Value.Equals(value, StringComparison.OrdinalIgnoreCase))))
            all.Add(new PluginValueChoice(unknown, "原有值（" + unknown + "）"));
        foreach (var choice in all)
        {
            var check = new CheckBox { Text = choice.Label, Checked = selected.Contains(choice.Value), Height = 27 };
            check.CheckedChanged += (_, _) => SelectionChanged?.Invoke(this, EventArgs.Empty);
            _choices.Add((choice.Value, check));
            Controls.Add(check);
        }
        Resize += (_, _) => SizeChecks();
        SizeChecks();
    }

    internal IReadOnlyList<string> SelectedValues => _choices.Where(choice => choice.Box.Checked)
        .Select(choice => choice.Value).ToArray();
    internal string Read() => string.Join(',', SelectedValues);

    private void SizeChecks()
    {
        if (_choices.Count == 0) return;
        int width = ClientSize.Width / _choices.Count;
        for (int i = 0; i < _choices.Count; i++)
            _choices[i].Box.SetBounds(i * width, 0, width, 27);
    }
}

internal sealed class PluginSingleChoiceInput : ComboBox
{
    private readonly IReadOnlyList<PluginValueChoice> _all;

    internal PluginSingleChoiceInput(string value, IReadOnlyList<PluginValueChoice> choices)
    {
        DropDownStyle = ComboBoxStyle.DropDownList;
        IntegralHeight = false;
        _all = choices;
        Items.AddRange(choices.Cast<object>().ToArray());
        SelectedItem = choices.FirstOrDefault(choice => choice.Value.Equals(value, StringComparison.OrdinalIgnoreCase));
        if (SelectedItem is null && value.Length > 0)
        {
            var original = new PluginValueChoice(value, "原有值（" + value + "）");
            Items.Add(original);
            SelectedItem = original;
        }
    }

    internal string Read() => (SelectedItem as PluginValueChoice)?.Value ?? "";

    internal void Restrict(IReadOnlyList<string> allowed, bool preserveInvalid = false)
    {
        string current = Read();
        BeginUpdate();
        try
        {
            Items.Clear();
            foreach (var choice in _all.Where(choice => allowed.Contains(choice.Value, StringComparer.OrdinalIgnoreCase)))
                Items.Add(choice);
            if (preserveInvalid && current.Length > 0 &&
                !allowed.Contains(current, StringComparer.OrdinalIgnoreCase))
                Items.Add(new PluginValueChoice(current, "原有值（不在候选中）"));
            SelectedItem = Items.Cast<PluginValueChoice>()
                .FirstOrDefault(choice => choice.Value.Equals(current, StringComparison.OrdinalIgnoreCase));
            if (SelectedItem is null && Items.Count > 0) SelectedIndex = 0;
        }
        finally { EndUpdate(); }
    }
}

// Config values remain in FufuLauncher INI format. Only their editor changes.
internal static class PluginOptionInput
{
    private sealed record KeyChoice(string Label, string Token, int VirtualKey)
    {
        public override string ToString() => Label;
    }

    private static readonly KeyChoice[] Keys = BuildKeys();
    private static readonly string[] Modifiers = BuildModifiers();

    internal static (Control Control, Func<string> Read) Create(string section, string name, string type,
        string value, string editor = "", string choices = "", string options = "")
    {
        IReadOnlyList<PluginValueChoice> available = !string.IsNullOrWhiteSpace(choices) ? ParseChoices(choices) : ParseOptions(options);
        if (editor.Equals("multi-select", StringComparison.OrdinalIgnoreCase))
        {
            if (available.Count > 0)
            {
                var multi = new PluginMultiChoiceInput(value, available);
                return (multi, multi.Read);
            }
        }
        if (editor.Equals("select", StringComparison.OrdinalIgnoreCase) ||
            type.Equals("enum", StringComparison.OrdinalIgnoreCase))
        {
            if (available.Count > 0)
            {
                var single = new PluginSingleChoiceInput(value, available);
                return (single, single.Read);
            }
        }
        bool virtualKey = type.Equals("key", StringComparison.OrdinalIgnoreCase);
        bool integer = type.Equals("int", StringComparison.OrdinalIgnoreCase) ||
            type.Equals("integer", StringComparison.OrdinalIgnoreCase);
        bool number = type.Equals("float", StringComparison.OrdinalIgnoreCase) ||
            type.Equals("number", StringComparison.OrdinalIgnoreCase);
        bool hotkey = section.Contains("Hotkey", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("热键", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("快捷键", StringComparison.OrdinalIgnoreCase);
        if (virtualKey || (integer && hotkey)) return VirtualKeyPicker(value);
        if (hotkey && (type.Equals("string", StringComparison.OrdinalIgnoreCase) ||
                       type.Equals("hotkey", StringComparison.OrdinalIgnoreCase)))
            return ChordPicker(value);
        if (integer || number) return Numeric(value, integer);
        var input = new TextBox { Text = value };
        return (input, () => input.Text.Trim());
    }

    private static IReadOnlyList<PluginValueChoice> ParseChoices(string choices)
    {
        var result = new List<PluginValueChoice>();
        foreach (string raw in choices.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = raw.Split(':', 2, StringSplitOptions.TrimEntries);
            if (parts[0].Length == 0 || result.Any(choice => choice.Value.Equals(parts[0], StringComparison.OrdinalIgnoreCase)))
                continue;
            result.Add(new PluginValueChoice(parts[0], parts.Length == 2 && parts[1].Length > 0 ? parts[1] : parts[0]));
        }
        return result;
    }

    private static IReadOnlyList<PluginValueChoice> ParseOptions(string options)
    {
        if (string.IsNullOrWhiteSpace(options)) return [];
        var result = new List<PluginValueChoice>();
        try
        {
            using var document = JsonDocument.Parse(options);
            if (document.RootElement.ValueKind != JsonValueKind.Array) return result;
            foreach (var item in document.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                string value = "", label = "";
                foreach (var property in item.EnumerateObject())
                {
                    if (property.Name.Equals("Value", StringComparison.OrdinalIgnoreCase))
                        value = property.Value.ToString();
                    else if (property.Name.Equals("Label", StringComparison.OrdinalIgnoreCase))
                        label = property.Value.ToString();
                }
                if (value.Length > 0 && !result.Any(choice => choice.Value.Equals(value, StringComparison.OrdinalIgnoreCase)))
                    result.Add(new PluginValueChoice(value, label.Length > 0 ? label : value));
            }
        }
        catch (JsonException) { }
        return result;
    }

    private static (Control, Func<string>) Numeric(string value, bool integer)
    {
        decimal parsed = 0;
        bool valid;
        if (integer)
        {
            valid = int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int whole);
            if (valid) parsed = whole;
        }
        else valid = decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed);
        if (!valid)
        {
            var text = new TextBox { Text = value };
            return (text, () => text.Text.Trim());
        }
        int places = integer ? 0 : DecimalPlaces(value);
        decimal increment = 1m;
        for (int i = 0; i < places; i++) increment /= 10m;
        var input = new NumericUpDown {
            Minimum = integer ? int.MinValue : Math.Min(-1000000000m, parsed),
            Maximum = integer ? int.MaxValue : Math.Max(1000000000m, parsed),
            DecimalPlaces = places, Increment = increment, Value = parsed,
            ThousandsSeparator = false
        };
        return (input, () => input.Value == parsed ? value :
            input.Value.ToString(integer ? "0" : "F" + places, CultureInfo.InvariantCulture));
    }

    private static int DecimalPlaces(string value)
    {
        int dot = value.IndexOf('.');
        if (dot < 0) return 3;
        int end = value.IndexOfAny(['e', 'E'], dot + 1);
        if (end < 0) end = value.Length;
        return Math.Clamp(end - dot - 1, 1, 6);
    }

    private static ComboBox NewPicker()
        => new() { DropDownStyle = ComboBoxStyle.DropDownList, IntegralHeight = false };

    private static (Control, Func<string>) VirtualKeyPicker(string value)
    {
        var picker = NewPicker();
        picker.Items.AddRange(Keys.Cast<object>().ToArray());
        KeyChoice? original = null;
        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int code))
            original = Keys.FirstOrDefault(choice => choice.VirtualKey == code);
        if (original is null)
        {
            original = new KeyChoice("原有按键（保留）", "", 0);
            picker.Items.Add(original);
        }
        picker.SelectedItem = original;
        return (picker, () => ReferenceEquals(picker.SelectedItem, original) ? value :
            ((KeyChoice)picker.SelectedItem!).VirtualKey.ToString(CultureInfo.InvariantCulture));
    }

    private static (Control, Func<string>) ChordPicker(string value)
    {
        var panel = new Panel { Height = 29 };
        var modifier = NewPicker();
        var key = NewPicker();
        modifier.Items.AddRange(Modifiers.Select(token => (object)(token.Length == 0 ? "无修饰键" : token.ToUpperInvariant())).ToArray());
        key.Items.AddRange(Keys.Cast<object>().ToArray());
        string normalized = "";
        bool known = LogicHotkeyInput.TryNormalize(value, out normalized);
        string[] parts = normalized.Length == 0 ? [] : normalized.Split('+');
        string token = parts.Length == 0 ? "" : parts[^1];
        string prefix = parts.Length <= 1 ? "" : string.Join('+', parts[..^1]);
        KeyChoice? original = known ? Keys.FirstOrDefault(choice => choice.Token == token) : null;
        int originalModifier = Array.IndexOf(Modifiers, prefix);
        if (original is null || originalModifier < 0)
        {
            original = new KeyChoice("原有设置（保留）", "", 0);
            key.Items.Add(original);
            if (originalModifier < 0) originalModifier = 0;
        }
        modifier.SelectedIndex = originalModifier;
        key.SelectedItem = original;
        panel.Controls.AddRange([modifier, key]);
        void SizePickers()
        {
            modifier.SetBounds(0, 0, Math.Max(78, panel.ClientSize.Width / 3), 28);
            key.SetBounds(modifier.Right + 5, 0, Math.Max(80, panel.ClientSize.Width - modifier.Right - 5), 28);
        }
        panel.Resize += (_, _) => SizePickers();
        SizePickers();
        return (panel, () => {
            var selected = (KeyChoice)key.SelectedItem!;
            if (ReferenceEquals(selected, original) && modifier.SelectedIndex == originalModifier) return value;
            if (selected.Label.StartsWith("原有设置", StringComparison.Ordinal)) return value;
            if (selected.Token.Length == 0) return "";
            string selectedModifier = Modifiers[modifier.SelectedIndex];
            return selectedModifier.Length == 0 ? selected.Token : selectedModifier + "+" + selected.Token;
        });
    }

    private static string[] BuildModifiers()
    {
        var values = new List<string>();
        for (int mask = 0; mask < 16; mask++)
        {
            var names = new List<string>();
            if ((mask & 1) != 0) names.Add("ctrl");
            if ((mask & 2) != 0) names.Add("alt");
            if ((mask & 4) != 0) names.Add("shift");
            if ((mask & 8) != 0) names.Add("win");
            values.Add(string.Join('+', names));
        }
        return values.ToArray();
    }

    private static KeyChoice[] BuildKeys()
    {
        var values = new List<KeyChoice> { new("未绑定", "", 0) };
        for (int n = 1; n <= 24; n++) values.Add(new($"F{n}", $"f{n}", 111 + n));
        for (char c = 'A'; c <= 'Z'; c++) values.Add(new(c.ToString(), char.ToLowerInvariant(c).ToString(), c));
        for (char c = '0'; c <= '9'; c++) values.Add(new(c.ToString(), c.ToString(), c));
        for (int n = 0; n <= 9; n++) values.Add(new($"数字键盘 {n}", $"numpad{n}", 96 + n));
        values.AddRange([
            new("空格", "space", 32), new("回车", "enter", 13), new("Tab", "tab", 9),
            new("Esc", "esc", 27), new("退格", "backspace", 8),
            new("Delete", "delete", 46), new("Insert", "insert", 45),
            new("Home", "home", 36), new("End", "end", 35),
            new("Page Up", "page_up", 33), new("Page Down", "page_down", 34),
            new("方向上", "up", 38), new("方向下", "down", 40),
            new("方向左", "left", 37), new("方向右", "right", 39),
            new("鼠标左键", "mouse_left", 1), new("鼠标右键", "mouse_right", 2),
            new("鼠标中键", "mouse_middle", 4), new("鼠标侧键 1", "mouse_x1", 5),
            new("鼠标侧键 2", "mouse_x2", 6),
            new("数字键盘 +", "numpad_add", 107), new("数字键盘 -", "numpad_subtract", 109),
            new("数字键盘 *", "numpad_multiply", 106), new("数字键盘 /", "numpad_divide", 111),
            new("数字键盘 .", "numpad_decimal", 110)
        ]);
        return values.ToArray();
    }
}
