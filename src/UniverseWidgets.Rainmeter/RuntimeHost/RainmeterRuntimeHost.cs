using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using UniverseWidgets.Core.Interfaces;
using UniverseWidgets.Rainmeter.Configuration;
using UniverseWidgets.Windows.NativeInterop;

namespace UniverseWidgets.Rainmeter.RuntimeHost;

public sealed class RainmeterBangExecutor
{
    public static IReadOnlyList<string> ParseBangs(string rawAction)
    {
        var list = new List<string>();
        if (string.IsNullOrWhiteSpace(rawAction))
        {
            return list;
        }

        var matches = Regex.Matches(rawAction, @"\[(!.+?)\]");
        if (matches.Count > 0)
        {
            foreach (Match m in matches)
            {
                list.Add(m.Groups[1].Value.Trim());
            }
        }
        else if (rawAction.TrimStart().StartsWith('!'))
        {
            list.Add(rawAction.Trim());
        }

        return list;
    }

    public static IReadOnlyList<string> TokenizeBang(string bang)
    {
        var tokens = new List<string>();
        var matches = Regex.Matches(bang, "\"([^\"]*)\"|(\\S+)");
        foreach (Match m in matches)
        {
            tokens.Add(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value);
        }
        return tokens;
    }

    public bool Execute(
        string bangLine,
        RainmeterSkinConfig config,
        Action<string, string>? onSetOption = null,
        Action<string, bool>? onMeterVisibility = null,
        Action<string, bool>? onGroupVisibility = null,
        Action<string>? onRefresh = null,
        Action<string>? onLog = null)
    {
        var tokens = TokenizeBang(bangLine);
        if (tokens.Count == 0) return false;

        string command = tokens[0].ToLowerInvariant();
        switch (command)
        {
            case "!setvariable" when tokens.Count >= 3:
                config.Variables[tokens[1]] = config.ReplaceVariables(tokens[2]);
                return true;

            case "!setoption" when tokens.Count >= 4:
                var sec = config.GetSection(tokens[1]);
                if (sec is not null)
                {
                    string val = config.ReplaceVariables(tokens[3]);
                    sec.SetOption(tokens[2], val);
                    onSetOption?.Invoke(tokens[1], tokens[2]);
                    return true;
                }
                return false;

            case "!writekeyvalue" when tokens.Count >= 4:
                string targetIni = tokens.Count >= 5 ? config.MakePathAbsolute(tokens[4]) : config.IniFilePath;
                RainmeterIniParser.WriteKeyValue(targetIni, tokens[1], tokens[2], tokens[3]);
                return true;

            case "!showmeter" when tokens.Count >= 2:
                onMeterVisibility?.Invoke(tokens[1], true);
                return true;

            case "!hidemeter" when tokens.Count >= 2:
                onMeterVisibility?.Invoke(tokens[1], false);
                return true;

            case "!showmetergroup" when tokens.Count >= 2:
                onGroupVisibility?.Invoke(tokens[1], true);
                return true;

            case "!hidemetergroup" when tokens.Count >= 2:
                onGroupVisibility?.Invoke(tokens[1], false);
                return true;

            case "!refresh":
                onRefresh?.Invoke(tokens.Count >= 2 ? tokens[1] : config.IniFilePath);
                return true;

            case "!log" when tokens.Count >= 2:
                onLog?.Invoke(tokens[1]);
                return true;

            default:
                return false;
        }
    }
}

public static class UpstreamRainmeterProcessHost
{
    private const string DummyWindowClass = "DummyRainWClass";

    public static string? DetectInstalledRainmeterExe()
    {
        string[] candidates =
        [
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Rainmeter", "Rainmeter.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Rainmeter", "Rainmeter.exe")
        ];

        return candidates.FirstOrDefault(File.Exists);
    }

    public static bool IsUpstreamRunning() =>
        Win32Native.FindWindowW(DummyWindowClass, null) != IntPtr.Zero;

    public static bool TrySendBang(string bang)
    {
        IntPtr hwnd = Win32Native.FindWindowW(DummyWindowClass, null);
        if (hwnd == IntPtr.Zero || string.IsNullOrWhiteSpace(bang))
        {
            return false;
        }

        byte[] payload = Encoding.Unicode.GetBytes(bang + "\0");
        var handle = GCHandle.Alloc(payload, GCHandleType.Pinned);
        try
        {
            var cds = new Win32Native.CopyDataStruct
            {
                DataId = new IntPtr(1),
                ByteCount = payload.Length,
                DataPointer = handle.AddrOfPinnedObject()
            };
            Win32Native.SendMessageW(hwnd, Win32Native.WM_COPYDATA, IntPtr.Zero, ref cds);
            return true;
        }
        finally
        {
            handle.Free();
        }
    }
}

public static class RainmeterSkinTemplateGenerator
{
    public static string CreateStarterSkin(string skinsRoot, string skinName, string author = "CatsBlock User")
    {
        string safeName = string.Concat(skinName.Where(c => !Path.GetInvalidFileNameChars().Contains(c))).Trim();
        if (string.IsNullOrWhiteSpace(safeName))
        {
            safeName = "NewSkin";
        }

        string dir = Path.Combine(skinsRoot, safeName);
        Directory.CreateDirectory(dir);
        Directory.CreateDirectory(Path.Combine(dir, "@Resources"));

        string iniPath = Path.Combine(dir, $"{safeName}.ini");
        string content = $"""
            [Rainmeter]
            Update=1000
            DynamicWindowSize=1

            [Metadata]
            Name={safeName}
            Author={author}
            Version=1.0.0

            [MeasureTime]
            Measure=Time
            Format=%H:%M:%S

            [MeterClock]
            Meter=String
            MeasureName=MeasureTime
            FontSize=18
            FontColor=237,239,242,255
            AntiAlias=1
            """;

        File.WriteAllText(iniPath, content, new UTF8Encoding(false));
        return iniPath;
    }
}
