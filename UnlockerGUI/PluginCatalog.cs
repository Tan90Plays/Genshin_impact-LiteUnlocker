using System.Text;

namespace UnlockerGUI;

internal sealed record PluginOption(string Section, string Name, string Type, string DefaultValue);
internal sealed record PluginDefinition(string Id, string Dll, string Name, string Description, PluginOption[] Options)
{
    internal string DirectoryPath => Path.Combine(Program.PluginsDir, Id);
    internal string ConfigPath => Path.Combine(DirectoryPath, "config.ini");
    internal string DllPath => Path.Combine(DirectoryPath, Dll);
}

internal static class PluginCatalog
{
    private static PluginOption O(string section, string name, string type, string value) => new(section, name, type, value);
    internal static readonly PluginDefinition Main =
        new("LiteUnlockerMain", "SimpleUnlocker.dll", "LiteUnlocker 主插件", "帧率、视角、视觉效果、合成烹饪与体验优化", [
            O("DebugConsole", "调试控制台", "bool", "0"),
            O("FpsUnlock", "解锁帧率", "bool", "1"), O("TargetFps", "当前帧率", "int", "120"),
            O("FpsPrimary", "主帧率", "int", "120"), O("FpsAlternate", "备选帧率，0 为关闭", "int", "0"),
            O("FpsToggleHotkey", "帧率切换热键", "key", "0"), O("VSync", "关闭垂直同步", "bool", "1"),
            O("FovUnlock", "修改视角", "bool", "1"), O("FovValue", "视角数值", "float", "60.0"),
            O("FovTransitionSpeed", "视角过渡速度", "float", "0.05"), O("FovLimitCheck", "过场镜头保护", "bool", "1"),
            O("RemoveTeamAnim", "移除队伍切换动画", "bool", "1"), O("EnableDomainMap", "秘境内跳转地图", "bool", "0"),
            O("DisableUltimateAnim", "移除大招动画", "bool", "0"), O("HideUID", "隐藏 UID", "bool", "1"),
            O("DisableFog", "关闭场景雾效", "bool", "0"), O("DisableCharFade", "关闭角色半透明", "bool", "0"),
            O("RedirectCraft", "随身合成台", "bool", "0"), O("CraftKey", "合成快捷键", "key", "123"),
            O("AutoCook", "随身烹饪", "bool", "0"), O("AutoCookKey", "烹饪快捷键", "key", "121")
        ]);
    internal static readonly string[] LegacyOptionalIds =
        ["SkillCdDisplayPlugin", "StygianHp", "LogicClock", "ExtraOptimizations", "ChascaBullets", "MityaC6"];

    internal static Dictionary<string, string> ReadValues(string path)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path)) return values;
        return ParseValues(File.ReadAllText(path, Encoding.UTF8));
    }

    internal static Dictionary<string, string> ParseValues(string content)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string section = "";
        foreach (string raw in content.Split('\n'))
        {
            string line = raw.Trim().TrimStart('\uFEFF');
            if (line.StartsWith('[') && line.EndsWith(']')) section = line[1..^1].Trim();
            else if (line.StartsWith("Value", StringComparison.OrdinalIgnoreCase))
            {
                int eq = line.IndexOf('=');
                if (eq > 0 && line[..eq].Trim().Equals("Value", StringComparison.OrdinalIgnoreCase)) values[section] = line[(eq + 1)..].Trim();
            }
        }
        return values;
    }

    internal static void EnsureMain(string? legacyConfig)
    {
        var legacy = legacyConfig is null ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) : ReadValues(legacyConfig);
        var plugin = Main;
        Directory.CreateDirectory(plugin.DirectoryPath);
        if (!File.Exists(plugin.ConfigPath))
        {
            var migrated = plugin.Options.ToDictionary(o => o.Section,
                o => legacy.TryGetValue(o.Section, out string? value) ? value : o.DefaultValue,
                StringComparer.OrdinalIgnoreCase);
            File.WriteAllText(plugin.ConfigPath, Render(plugin, migrated), new UTF8Encoding(false));
        }
        UpgradeMainKeyTypes(plugin.ConfigPath);
        string dllPath = File.Exists(plugin.DllPath) ? plugin.DllPath
            : File.Exists(plugin.DllPath + ".disabled") ? plugin.DllPath + ".disabled" : plugin.DllPath;
        Program.ExtractResource("Bundled." + plugin.Dll, dllPath);
    }

    // Existing portable configs retain values across upgrades. Only switch metadata
    // when the existing value is already a numeric VK code or is unbound.
    private static void UpgradeMainKeyTypes(string path)
    {
        var lines = File.ReadAllLines(path, Encoding.UTF8).ToList();
        string section = "";
        int typeLine = -1, valueLine = -1;
        bool dirty = false;
        void UpgradeSection()
        {
            if (typeLine < 0 || valueLine < 0 ||
                !new[] { "FpsToggleHotkey", "CraftKey", "AutoCookKey" }.Contains(section, StringComparer.OrdinalIgnoreCase)) return;
            int equal = lines[valueLine].IndexOf('=');
            string value = equal < 0 ? "" : lines[valueLine][(equal + 1)..].Trim();
            string type = lines[typeLine][(lines[typeLine].IndexOf('=') + 1)..].Trim();
            if (section.Equals("FpsToggleHotkey", StringComparison.OrdinalIgnoreCase) &&
                type.Equals("string", StringComparison.OrdinalIgnoreCase) && value.Length > 0)
                return; // Legacy chords and single-digit string keys retain their meaning.
            if (value.Length > 0 && !int.TryParse(value, out _)) return;
            if (!type.Equals("key", StringComparison.OrdinalIgnoreCase))
            { lines[typeLine] = "Type = key"; dirty = true; }
            if (value.Length == 0)
            { lines[valueLine] = "Value = 0"; dirty = true; }
        }
        for (int i = 0; i <= lines.Count; i++)
        {
            string line = i < lines.Count ? lines[i].Trim().TrimStart('\uFEFF') : "[End]";
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                UpgradeSection();
                section = line[1..^1].Trim(); typeLine = -1; valueLine = -1;
                continue;
            }
            int equal = line.IndexOf('=');
            if (equal < 0) continue;
            if (line[..equal].Trim().Equals("Type", StringComparison.OrdinalIgnoreCase)) typeLine = i;
            else if (line[..equal].Trim().Equals("Value", StringComparison.OrdinalIgnoreCase)) valueLine = i;
        }
        if (!dirty) return;
        string temp = path + ".tmp";
        File.WriteAllLines(temp, lines, new UTF8Encoding(false));
        File.Move(temp, path, true);
    }

    // Previous local builds auto-installed the six optional plugins. Preserve their
    // settings outside Plugins so they cannot be injected until manually imported.
    internal static void ArchivePreviouslyBundled(bool previousVersion)
    {
        string archive = Path.Combine(Program.RuntimeDir, "legacy-plugins");
        string marker = Path.Combine(Program.RuntimeDir, ".optional-plugins-archived");
        if (File.Exists(marker)) return;
        Directory.CreateDirectory(archive);
        foreach (string id in previousVersion ? LegacyOptionalIds : Array.Empty<string>())
        {
            string source = Path.Combine(Program.PluginsDir, id);
            if (!Directory.Exists(source)) continue;
            string destination = Path.Combine(archive, id);
            if (Directory.Exists(destination))
                destination = Path.Combine(archive, id + "-" + Guid.NewGuid().ToString("N")[..8]);
            Directory.Move(source, destination);
        }
        File.WriteAllText(marker, "Optional plugins are imported manually.\n", new UTF8Encoding(false));
    }

    // Older releases placed the main DLL, config and diagnostics directly in
    // Plugins. Keep a recoverable copy after migration; the new loader ignores
    // root-level files and injects only plugin subdirectories.
    internal static void ArchiveLegacyRootFiles()
    {
        string archive = Path.Combine(Program.RuntimeDir, "legacy-root");
        foreach (string name in new[] { "config.ini", "SimpleUnlocker.dll", "unlocker.log", "diag.json" })
        {
            string source = Path.Combine(Program.PluginsDir, name);
            if (!File.Exists(source)) continue;
            Directory.CreateDirectory(archive);
            string destination = Path.Combine(archive, name);
            if (File.Exists(destination))
                destination = Path.Combine(archive, Path.GetFileNameWithoutExtension(name) +
                    "-" + DateTime.Now.ToString("yyyyMMdd-HHmmssfff") + Path.GetExtension(name));
            try { File.Move(source, destination); }
            catch (IOException) { } // A running old game may still hold its log.
            catch (UnauthorizedAccessException) { }
        }
    }

    private static string Render(PluginDefinition plugin, IReadOnlyDictionary<string, string> values)
    {
        var sb = new StringBuilder();
        sb.AppendLine("[General]");
        sb.AppendLine($"Name = {plugin.Name}");
        sb.AppendLine($"Description = {plugin.Description}");
        sb.AppendLine("Developer = LiteUnlocker");
        sb.AppendLine($"File = {plugin.Dll}");
        sb.AppendLine("Version = 1.2.1");
        foreach (var option in plugin.Options)
        {
            sb.AppendLine(); sb.AppendLine($"[{option.Section}]");
            sb.AppendLine($"Name = {option.Name}");
            sb.AppendLine($"Type = {option.Type}");
            sb.AppendLine($"Value = {values[option.Section]}");
        }
        return sb.ToString();
    }

    // Update only known Value lines, retaining metadata and third-party options.
    internal static void SaveValues(string path, IReadOnlyDictionary<string, string> changes)
    {
        if (!File.Exists(path) || changes.Count == 0) return;
        var lines = File.ReadAllLines(path, Encoding.UTF8).ToList();
        string section = "";
        bool dirty = false;
        var pending = new Dictionary<string, string>(changes, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i].Trim().TrimStart('\uFEFF');
            if (line.StartsWith('[') && line.EndsWith(']')) section = line[1..^1].Trim();
            else if (pending.TryGetValue(section, out string? value))
            {
                int eq = line.IndexOf('=');
                if (eq > 0 && line[..eq].Trim().Equals("Value", StringComparison.OrdinalIgnoreCase))
                {
                    if (!line[(eq + 1)..].Trim().Equals(value, StringComparison.Ordinal))
                    { lines[i] = "Value = " + value; dirty = true; }
                    pending.Remove(section);
                }
            }
        }
        foreach (var pair in pending) { lines.Add(""); lines.Add("[" + pair.Key + "]"); lines.Add("Value = " + pair.Value); dirty = true; }
        if (!dirty) return;
        string temp = path + ".tmp";
        File.WriteAllLines(temp, lines, new UTF8Encoding(false));
        File.Move(temp, path, true);
    }

}
