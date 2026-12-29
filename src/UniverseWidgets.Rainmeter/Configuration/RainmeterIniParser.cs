using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace UniverseWidgets.Rainmeter.Configuration;

public sealed class RainmeterIniSection
{
    public string Name { get; }
    public Dictionary<string, string> Options { get; } = new(StringComparer.OrdinalIgnoreCase);

    public RainmeterIniSection(string name)
    {
        Name = name;
    }

    public string GetString(string key, string fallback = "") =>
        Options.TryGetValue(key, out var val) ? val : fallback;

    public bool TryGetString(string key, out string value) =>
        Options.TryGetValue(key, out value!);

    public void SetOption(string key, string value) => Options[key] = value;
}

public sealed class RainmeterSkinConfig
{
    public string IniFilePath { get; }
    public string SkinsRootPath { get; }
    public string SettingsPath { get; }
    public string ResourcesPath { get; }
    public Dictionary<string, RainmeterIniSection> Sections { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> Variables { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> IncludedFiles { get; } = new();
    public List<string> Warnings { get; } = new();

    public RainmeterSkinConfig(string iniFilePath, string skinsRootPath, string settingsPath)
    {
        IniFilePath = Path.GetFullPath(iniFilePath);
        SkinsRootPath = Path.GetFullPath(skinsRootPath);
        SettingsPath = Path.GetFullPath(settingsPath);
        ResourcesPath = FindResourcesDirectory(IniFilePath, SkinsRootPath);
        SeedBuiltInVariables();
    }

    public RainmeterIniSection? GetSection(string name) =>
        Sections.TryGetValue(name, out var s) ? s : null;

    public IEnumerable<RainmeterIniSection> GetMeasureSections() =>
        Sections.Values.Where(s => s.Options.ContainsKey("Measure"));

    public IEnumerable<RainmeterIniSection> GetMeterSections() =>
        Sections.Values.Where(s => s.Options.ContainsKey("Meter"));

    public string ReplaceVariables(string input, Func<string, string?>? sectionResolver = null, int maxDepth = 8)
    {
        if (string.IsNullOrEmpty(input))
        {
            return string.Empty;
        }

        string current = input;
        for (int depth = 0; depth < maxDepth; depth++)
        {
            bool changed = false;

            string next = Regex.Replace(current, @"#([^#\r\n]+)#", m =>
            {
                string key = m.Groups[1].Value;
                if (Variables.TryGetValue(key, out var val))
                {
                    changed = true;
                    return val;
                }
                return m.Value;
            });

            if (sectionResolver is not null)
            {
                next = Regex.Replace(next, @"\[([&]?[A-Za-z0-9_.\-]+(?::[A-Za-z0-9_,]+)?)\]", m =>
                {
                    var expr = m.Groups[1].Value;
                    if (expr.StartsWith('!'))
                    {
                        return m.Value;
                    }

                    var resolved = sectionResolver(expr);
                    if (resolved is not null)
                    {
                        changed = true;
                        return resolved;
                    }

                    return m.Value;
                });
            }

            current = next;
            if (!changed)
            {
                break;
            }
        }

        return current;
    }

    public string MakePathAbsolute(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        string expanded = ReplaceVariables(path);
        if (Path.IsPathRooted(expanded))
        {
            return Path.GetFullPath(expanded);
        }

        string dir = Path.GetDirectoryName(IniFilePath) ?? SkinsRootPath;
        return Path.GetFullPath(Path.Combine(dir, expanded));
    }

    public static string ApplySubstitute(string input, string substituteSpec, bool useRegex)
    {
        if (string.IsNullOrEmpty(input) || string.IsNullOrWhiteSpace(substituteSpec))
        {
            return input;
        }

        string current = input;
        var pairs = Regex.Matches(substituteSpec, "\"([^\"]*)\"\\s*:\\s*\"([^\"]*)\"");
        foreach (Match p in pairs)
        {
            string pattern = p.Groups[1].Value;
            string replacement = p.Groups[2].Value;
            if (useRegex)
            {
                try
                {
                    current = Regex.Replace(current, pattern, replacement);
                }
                catch
                {
                }
            }
            else
            {
                current = current.Replace(pattern, replacement, StringComparison.Ordinal);
            }
        }

        return current;
    }

    private void SeedBuiltInVariables()
    {
        string currentDir = (Path.GetDirectoryName(IniFilePath) ?? SkinsRootPath).TrimEnd('\\') + "\\";
        string relative = Path.GetRelativePath(SkinsRootPath, currentDir);
        string rootConfig = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
        string rootConfigPath = Path.Combine(SkinsRootPath, rootConfig).TrimEnd('\\') + "\\";

        Variables["@"] = ResourcesPath.TrimEnd('\\') + "\\";
        Variables["CURRENTPATH"] = currentDir;
        Variables["CURRENTFILE"] = Path.GetFileName(IniFilePath);
        Variables["ROOTCONFIGPATH"] = rootConfigPath;
        Variables["ROOTCONFIG"] = rootConfig;
        Variables["CONFIG"] = relative.TrimEnd('\\', '/');
        Variables["SKINSPATH"] = SkinsRootPath.TrimEnd('\\') + "\\";
        Variables["SETTINGSPATH"] = SettingsPath.TrimEnd('\\') + "\\";
        Variables["PROGRAMPATH"] = AppContext.BaseDirectory.TrimEnd('\\') + "\\";
        Variables["CRLF"] = "\r\n";
        Variables["TAB"] = "\t";
        Variables["SCREENAREAWIDTH"] = System.Windows.SystemParameters.PrimaryScreenWidth.ToString("F0");
        Variables["SCREENAREAHEIGHT"] = System.Windows.SystemParameters.PrimaryScreenHeight.ToString("F0");
        Variables["WORKAREAWIDTH"] = System.Windows.SystemParameters.WorkArea.Width.ToString("F0");
        Variables["WORKAREAHEIGHT"] = System.Windows.SystemParameters.WorkArea.Height.ToString("F0");
    }

    private static string FindResourcesDirectory(string iniPath, string skinsRoot)
    {
        var dir = Path.GetDirectoryName(iniPath);
        while (!string.IsNullOrEmpty(dir))
        {
            string candidate = Path.Combine(dir, "@Resources");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            if (string.Equals(dir.TrimEnd('\\'), skinsRoot.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            dir = Directory.GetParent(dir)?.FullName;
        }

        return Path.Combine(Path.GetDirectoryName(iniPath) ?? skinsRoot, "@Resources");
    }
}

public static class RainmeterIniParser
{
    public static RainmeterSkinConfig ParseFile(string iniFilePath, string? skinsRootPath = null, string? settingsPath = null)
    {
        string fullIni = Path.GetFullPath(iniFilePath);
        string root = skinsRootPath ?? Path.GetDirectoryName(Path.GetDirectoryName(fullIni) ?? fullIni) ?? Path.GetDirectoryName(fullIni)!;
        string settings = settingsPath ?? Path.GetDirectoryName(root) ?? root;

        var config = new RainmeterSkinConfig(fullIni, root, settings);
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        LoadFileRecursive(fullIni, config, visited);
        ResolveInheritanceAndStyles(config);
        return config;
    }

    public static string ReadTextDetectEncoding(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
        }

        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        }

        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(bytes);
        }
    }

    public static void WriteKeyValue(string iniFilePath, string sectionName, string key, string value)
    {
        string content = File.Exists(iniFilePath) ? ReadTextDetectEncoding(iniFilePath) : string.Empty;
        var lines = content.Replace("\r\n", "\n").Split('\n').ToList();
        bool inSection = false;
        int sectionInsertIdx = -1;
        bool updated = false;

        for (int i = 0; i < lines.Count; i++)
        {
            string trimmed = lines[i].Trim();
            if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
            {
                if (inSection && !updated)
                {
                    lines.Insert(i, $"{key}={value}");
                    updated = true;
                    break;
                }

                string sec = trimmed[1..^1].Trim();
                inSection = sec.Equals(sectionName, StringComparison.OrdinalIgnoreCase);
                if (inSection)
                {
                    sectionInsertIdx = i + 1;
                }
                continue;
            }

            if (inSection && !trimmed.StartsWith(';') && trimmed.Contains('='))
            {
                int eq = trimmed.IndexOf('=');
                string existingKey = trimmed[..eq].Trim();
                if (existingKey.Equals(key, StringComparison.OrdinalIgnoreCase))
                {
                    lines[i] = $"{key}={value}";
                    updated = true;
                    break;
                }
                sectionInsertIdx = i + 1;
            }
        }

        if (!updated)
        {
            if (inSection && sectionInsertIdx >= 0)
            {
                lines.Insert(sectionInsertIdx, $"{key}={value}");
            }
            else
            {
                if (lines.Count > 0 && !string.IsNullOrEmpty(lines[^1]))
                {
                    lines.Add(string.Empty);
                }
                lines.Add($"[{sectionName}]");
                lines.Add($"{key}={value}");
            }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(iniFilePath))!);
        File.WriteAllText(iniFilePath, string.Join("\r\n", lines), new UTF8Encoding(false));
    }

    private static void LoadFileRecursive(string filePath, RainmeterSkinConfig config, HashSet<string> visited)
    {
        string full = Path.GetFullPath(filePath);
        if (!File.Exists(full) || !visited.Add(full))
        {
            return;
        }

        config.IncludedFiles.Add(full);
        string text = ReadTextDetectEncoding(full);
        string? currentSectionName = null;
        var includes = new List<string>();

        foreach (var rawLine in text.Split('\n'))
        {
            string line = rawLine.Trim('\r', ' ', '\t');
            if (line.Length == 0 || line.StartsWith(';'))
            {
                continue;
            }

            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                currentSectionName = line[1..^1].Trim();
                if (!config.Sections.ContainsKey(currentSectionName))
                {
                    config.Sections[currentSectionName] = new RainmeterIniSection(currentSectionName);
                }
                continue;
            }

            int eq = line.IndexOf('=');
            if (eq <= 0 || currentSectionName is null)
            {
                continue;
            }

            string key = line[..eq].Trim();
            string value = line[(eq + 1)..].Trim();

            var section = config.Sections[currentSectionName];
            section.SetOption(key, value);

            if (currentSectionName.Equals("Variables", StringComparison.OrdinalIgnoreCase))
            {
                config.Variables[key] = value;
            }

            if (key.StartsWith("@Include", StringComparison.OrdinalIgnoreCase))
            {
                includes.Add(value);
            }
        }

        string baseDir = Path.GetDirectoryName(full) ?? config.SkinsRootPath;
        foreach (var inc in includes)
        {
            string expanded = config.ReplaceVariables(inc);
            string resolved = Path.IsPathRooted(expanded)
                ? expanded
                : Path.Combine(baseDir, expanded);

            if (File.Exists(resolved))
            {
                LoadFileRecursive(resolved, config, visited);
            }
            else
            {
                config.Warnings.Add($"Missing @Include file: {expanded}");
            }
        }
    }

    private static void ResolveInheritanceAndStyles(RainmeterSkinConfig config)
    {
        foreach (var section in config.Sections.Values.ToList())
        {
            if (section.TryGetString("@Inherit", out var inheritSpec) &&
                config.Sections.TryGetValue(inheritSpec.Trim(), out var parent))
            {
                foreach (var kv in parent.Options)
                {
                    if (!section.Options.ContainsKey(kv.Key))
                    {
                        section.Options[kv.Key] = kv.Value;
                    }
                }
            }

            if (section.TryGetString("MeterStyle", out var styleSpec))
            {
                var styles = styleSpec.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                for (int i = styles.Length - 1; i >= 0; i--)
                {
                    if (config.Sections.TryGetValue(styles[i], out var styleSection))
                    {
                        foreach (var kv in styleSection.Options)
                        {
                            if (!section.Options.ContainsKey(kv.Key))
                            {
                                section.Options[kv.Key] = kv.Value;
                            }
                        }
                    }
                }
            }
        }
    }
}
