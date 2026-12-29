using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using UniverseWidgets.Core.Models;
using UniverseWidgets.Rainmeter.Configuration;

namespace UniverseWidgets.Rainmeter.Measures;

public sealed class RainmeterMeasureContext
{
    public required RainmeterSkinConfig Config { get; init; }
    public HardwareSnapshot? Hardware { get; set; }
    public Func<string, string?>? SectionValueResolver { get; set; }
    public Func<string, bool>? AllowNetworkDomain { get; set; }
    public Func<string, string, bool>? ApproveRunCommand { get; set; }
    public Action<string>? ExecuteBang { get; set; }
    public HttpClient HttpClient { get; init; } = new() { Timeout = TimeSpan.FromSeconds(10) };
    public int TickCounter { get; set; }
}

public abstract class RainmeterMeasure
{
    public string Name { get; }
    public string MeasureType { get; }
    public RainmeterIniSection Section { get; }

    public double NumberValue { get; protected set; }
    public string StringValue { get; protected set; } = string.Empty;
    public double MinValue { get; set; }
    public double MaxValue { get; set; } = 100;
    public bool IsDisabled { get; set; }
    public bool IsPaused { get; set; }
    public int UpdateDivider { get; set; } = 1;
    public bool InvertMeasure { get; set; }
    public bool DynamicVariables { get; set; }

    protected RainmeterMeasure(RainmeterIniSection section)
    {
        Name = section.Name;
        MeasureType = section.GetString("Measure");
        Section = section;
        UpdateDivider = int.TryParse(section.GetString("UpdateDivider", "1"), out int ud) ? ud : 1;
        IsDisabled = section.GetString("Disabled", "0") == "1";
        IsPaused = section.GetString("Paused", "0") == "1";
        InvertMeasure = section.GetString("InvertMeasure", "0") == "1";
        DynamicVariables = section.GetString("DynamicVariables", "0") == "1";
        if (double.TryParse(section.GetString("MinValue"), NumberStyles.Any, CultureInfo.InvariantCulture, out double min)) MinValue = min;
        if (double.TryParse(section.GetString("MaxValue"), NumberStyles.Any, CultureInfo.InvariantCulture, out double max)) MaxValue = max;
    }

    public void Update(RainmeterMeasureContext context)
    {
        if (IsDisabled || IsPaused)
        {
            return;
        }

        if (UpdateDivider > 1 && context.TickCounter % UpdateDivider != 0)
        {
            return;
        }

        double prevNumber = NumberValue;
        string prevString = StringValue;
        UpdateCore(context);

        if (Section.TryGetString("Substitute", out var subSpec))
        {
            bool useRegex = Section.GetString("RegExpSubstitute", "0") == "1";
            StringValue = RainmeterSkinConfig.ApplySubstitute(StringValue, subSpec, useRegex);
        }

        if (Section.TryGetString("IfCondition", out var ifCond))
        {
            string expanded = context.Config.ReplaceVariables(ifCond, context.SectionValueResolver);
            bool result = RainmeterMathParser.Evaluate(expanded) != 0;
            string actionKey = result ? "IfTrueAction" : "IfFalseAction";
            if (Section.TryGetString(actionKey, out var action))
            {
                context.ExecuteBang?.Invoke(context.Config.ReplaceVariables(action, context.SectionValueResolver));
            }
        }

        if (Section.TryGetString("IfMatch", out var ifMatch))
        {
            try
            {
                bool matched = Regex.IsMatch(StringValue, ifMatch);
                string key = matched ? "IfMatchAction" : "IfNotMatchAction";
                if (Section.TryGetString(key, out var act))
                {
                    context.ExecuteBang?.Invoke(act);
                }
            }
            catch { }
        }

        if (Section.TryGetString("OnChangeAction", out var onChange) &&
            (Math.Abs(prevNumber - NumberValue) > double.Epsilon || !string.Equals(prevString, StringValue, StringComparison.Ordinal)))
        {
            context.ExecuteBang?.Invoke(onChange);
        }

        if (Section.TryGetString("OnUpdateAction", out var onUpdate))
        {
            context.ExecuteBang?.Invoke(onUpdate);
        }
    }

    protected abstract void UpdateCore(RainmeterMeasureContext context);
    public virtual void ExecuteCommand(string args, RainmeterMeasureContext context) { }
    public virtual string? GetSubValue(string index) => index == "0" ? StringValue : null;
}

public static class RainmeterMeasureFactory
{
    public static readonly IReadOnlyList<string> DocumentedMeasures =
    [
        "ActionTimer", "AdvancedCPU", "Audio", "AudioLevel", "Calc", "CoreTemp", "CPU",
        "DragDrop", "FileView", "FolderInfo", "FreeDiskSpace", "InputText", "Loop",
        "MediaKey", "Memory", "Mouse", "Net", "NowPlaying", "PerfMon", "Ping", "Plugin",
        "Power", "Process", "Quote", "RecycleManager", "Registry", "ResMon", "RunCommand",
        "Script", "String", "SysInfo", "Time", "Uptime", "UsageMonitor", "WebParser",
        "WiFiStatus", "WindowMessage"
    ];

    public static RainmeterMeasure Create(RainmeterIniSection section)
    {
        string type = section.GetString("Measure").Trim().ToLowerInvariant();
        return type switch
        {
            "time" => new TimeMeasure(section),
            "calc" => new CalcMeasure(section),
            "string" => new StringMeasure(section),
            "cpu" or "advancedcpu" => new CpuMeasure(section),
            "memory" or "physicalmemory" or "virtualmemory" or "swapmemory" => new MemoryMeasure(section),
            "freediskspace" => new FreeDiskSpaceMeasure(section),
            "net" or "netin" or "netout" or "nettotal" => new NetMeasure(section),
            "uptime" => new UptimeMeasure(section),
            "power" => new PowerMeasure(section),
            "sysinfo" => new SysInfoMeasure(section),
            "registry" => new RegistryMeasure(section),
            "folderinfo" => new FolderInfoMeasure(section),
            "fileview" => new FileViewMeasure(section),
            "quote" => new QuoteMeasure(section),
            "loop" => new LoopMeasure(section),
            "webparser" => new WebParserMeasure(section),
            "runcommand" => new RunCommandMeasure(section),
            "wifistatus" => new WifiStatusMeasure(section),
            "coretemp" => new CoreTempMeasure(section),
            "process" => new ProcessMeasure(section),
            _ => new StubSafeMeasure(section)
        };
    }
}

public sealed class TimeMeasure(RainmeterIniSection s) : RainmeterMeasure(s)
{
    protected override void UpdateCore(RainmeterMeasureContext ctx)
    {
        var now = DateTime.Now;
        NumberValue = (now - new DateTime(1601, 1, 1)).TotalSeconds;
        string fmt = Section.GetString("Format", "%Y-%m-%d %H:%M:%S");
        StringValue = ConvertStrftime(now, fmt);
    }

    public static string ConvertStrftime(DateTime dt, string fmt) => fmt
        .Replace("%Y", dt.ToString("yyyy", CultureInfo.InvariantCulture))
        .Replace("%y", dt.ToString("yy", CultureInfo.InvariantCulture))
        .Replace("%m", dt.ToString("MM", CultureInfo.InvariantCulture))
        .Replace("%d", dt.ToString("dd", CultureInfo.InvariantCulture))
        .Replace("%H", dt.ToString("HH", CultureInfo.InvariantCulture))
        .Replace("%I", dt.ToString("hh", CultureInfo.InvariantCulture))
        .Replace("%M", dt.ToString("mm", CultureInfo.InvariantCulture))
        .Replace("%S", dt.ToString("ss", CultureInfo.InvariantCulture))
        .Replace("%p", dt.ToString("tt", CultureInfo.InvariantCulture))
        .Replace("%A", dt.ToString("dddd", CultureInfo.CurrentCulture))
        .Replace("%a", dt.ToString("ddd", CultureInfo.CurrentCulture))
        .Replace("%B", dt.ToString("MMMM", CultureInfo.CurrentCulture))
        .Replace("%b", dt.ToString("MMM", CultureInfo.CurrentCulture));
}

public sealed class CalcMeasure(RainmeterIniSection s) : RainmeterMeasure(s)
{
    protected override void UpdateCore(RainmeterMeasureContext ctx)
    {
        string raw = Section.GetString("Formula", "0");
        string expanded = ctx.Config.ReplaceVariables(raw, ctx.SectionValueResolver);
        NumberValue = RainmeterMathParser.Evaluate(expanded, 0);
        StringValue = NumberValue.ToString(CultureInfo.InvariantCulture);
    }
}

public sealed class StringMeasure(RainmeterIniSection s) : RainmeterMeasure(s)
{
    protected override void UpdateCore(RainmeterMeasureContext ctx)
    {
        string raw = Section.GetString("String", string.Empty);
        StringValue = ctx.Config.ReplaceVariables(raw, ctx.SectionValueResolver);
        NumberValue = double.TryParse(StringValue, NumberStyles.Any, CultureInfo.InvariantCulture, out double d) ? d : 0;
    }
}

public sealed class CpuMeasure(RainmeterIniSection s) : RainmeterMeasure(s)
{
    protected override void UpdateCore(RainmeterMeasureContext ctx)
    {
        NumberValue = ctx.Hardware?.Cpu.UsagePercent ?? 0;
        if (InvertMeasure) NumberValue = 100 - NumberValue;
        StringValue = NumberValue.ToString("F1", CultureInfo.InvariantCulture);
    }
}

public sealed class MemoryMeasure(RainmeterIniSection s) : RainmeterMeasure(s)
{
    protected override void UpdateCore(RainmeterMeasureContext ctx)
    {
        if (ctx.Hardware is null) return;
        MaxValue = ctx.Hardware.Memory.TotalBytes;
        NumberValue = InvertMeasure ? ctx.Hardware.Memory.AvailableBytes : ctx.Hardware.Memory.UsedBytes;
        StringValue = NumberValue.ToString("F0", CultureInfo.InvariantCulture);
    }
}

public sealed class FreeDiskSpaceMeasure(RainmeterIniSection s) : RainmeterMeasure(s)
{
    protected override void UpdateCore(RainmeterMeasureContext ctx)
    {
        string driveName = Section.GetString("Drive", "C:\\");
        if (!driveName.EndsWith('\\')) driveName += "\\";
        var drive = ctx.Hardware?.Disks.FirstOrDefault(d => d.Name.Equals(driveName, StringComparison.OrdinalIgnoreCase));
        if (drive is null)
        {
            try
            {
                var info = new DriveInfo(driveName);
                if (!info.IsReady) return;
                MaxValue = info.TotalSize;
                NumberValue = InvertMeasure ? info.TotalSize - info.AvailableFreeSpace : info.AvailableFreeSpace;
            }
            catch { return; }
        }
        else
        {
            MaxValue = drive.TotalBytes;
            NumberValue = InvertMeasure ? drive.UsedBytes : drive.FreeBytes;
        }

        StringValue = NumberValue.ToString("F0", CultureInfo.InvariantCulture);
    }
}

public sealed class NetMeasure(RainmeterIniSection s) : RainmeterMeasure(s)
{
    protected override void UpdateCore(RainmeterMeasureContext ctx)
    {
        var adapter = ctx.Hardware?.NetworkAdapters.FirstOrDefault(a => a.IsConnected)
                      ?? ctx.Hardware?.NetworkAdapters.FirstOrDefault();
        if (adapter is null) return;
        string t = MeasureType.ToLowerInvariant();
        NumberValue = t switch
        {
            "netin" => adapter.DownloadBytesPerSecond,
            "netout" => adapter.UploadBytesPerSecond,
            _ => adapter.DownloadBytesPerSecond + adapter.UploadBytesPerSecond
        };
        StringValue = NumberValue.ToString("F0", CultureInfo.InvariantCulture);
    }
}

public sealed class UptimeMeasure(RainmeterIniSection s) : RainmeterMeasure(s)
{
    protected override void UpdateCore(RainmeterMeasureContext ctx)
    {
        var ts = ctx.Hardware?.Uptime.Uptime ?? TimeSpan.FromMilliseconds(Environment.TickCount64);
        NumberValue = ts.TotalSeconds;
        StringValue = $"{(int)ts.TotalDays}d {ts.Hours}:{ts.Minutes:D2}:{ts.Seconds:D2}";
    }
}

public sealed class PowerMeasure(RainmeterIniSection s) : RainmeterMeasure(s)
{
    protected override void UpdateCore(RainmeterMeasureContext ctx)
    {
        if (ctx.Hardware is null) return;
        string plugin = Section.GetString("PowerState", "Percent").ToLowerInvariant();
        NumberValue = plugin switch
        {
            "acline" => ctx.Hardware.Battery.IsOnAcPower ? 1 : 0,
            "status" => ctx.Hardware.Battery.IsCharging ? 1 : 0,
            _ => ctx.Hardware.Battery.ChargePercent ?? 0
        };
        StringValue = NumberValue.ToString("F0", CultureInfo.InvariantCulture);
    }
}

public sealed class SysInfoMeasure(RainmeterIniSection s) : RainmeterMeasure(s)
{
    protected override void UpdateCore(RainmeterMeasureContext ctx)
    {
        string type = Section.GetString("SysInfoType", "COMPUTER_NAME").ToUpperInvariant();
        StringValue = type switch
        {
            "COMPUTER_NAME" => Environment.MachineName,
            "USER_NAME" => Environment.UserName,
            "OS_VERSION" => Environment.OSVersion.VersionString,
            "NUM_MONITORS" => "1",
            "ARCHITECTURE" => System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString(),
            _ => Environment.MachineName
        };
    }
}

public sealed class RegistryMeasure(RainmeterIniSection s) : RainmeterMeasure(s)
{
    protected override void UpdateCore(RainmeterMeasureContext ctx)
    {
        string path = Section.GetString("RegHKey", "HKEY_CURRENT_USER");
        string subKey = Section.GetString("RegKey", "");
        string valName = Section.GetString("RegValue", "");
        try
        {
            RegistryKey? root = path.ToUpperInvariant() switch
            {
                "HKEY_LOCAL_MACHINE" or "HKLM" => Registry.LocalMachine,
                _ => Registry.CurrentUser
            };
            using var key = root.OpenSubKey(subKey, false);
            var val = key?.GetValue(valName);
            StringValue = val?.ToString() ?? string.Empty;
            NumberValue = double.TryParse(StringValue, NumberStyles.Any, CultureInfo.InvariantCulture, out double d) ? d : 0;
        }
        catch { StringValue = string.Empty; }
    }
}

public sealed class FolderInfoMeasure(RainmeterIniSection s) : RainmeterMeasure(s)
{
    protected override void UpdateCore(RainmeterMeasureContext ctx)
    {
        string folder = ctx.Config.MakePathAbsolute(Section.GetString("Folder", ""));
        if (!Directory.Exists(folder))
        {
            NumberValue = 0;
            StringValue = "0";
            return;
        }

        string infoType = Section.GetString("InfoType", "FileCount").ToLowerInvariant();
        try
        {
            var files = Directory.EnumerateFiles(folder, Section.GetString("IncludeFiles", "*"), SearchOption.TopDirectoryOnly).ToList();
            NumberValue = infoType switch
            {
                "foldersize" => files.Sum(f => new FileInfo(f).Length),
                "foldercount" => Directory.EnumerateDirectories(folder).Count(),
                _ => files.Count
            };
            StringValue = NumberValue.ToString("F0", CultureInfo.InvariantCulture);
        }
        catch { }
    }
}

public sealed class FileViewMeasure(RainmeterIniSection s) : RainmeterMeasure(s)
{
    private List<string> _entries = new();

    protected override void UpdateCore(RainmeterMeasureContext ctx)
    {
        string path = ctx.Config.MakePathAbsolute(Section.GetString("Path", ""));
        if (!Directory.Exists(path)) return;
        try
        {
            _entries = Directory.EnumerateFileSystemEntries(path).Take(200).ToList();
            NumberValue = _entries.Count;
            StringValue = _entries.FirstOrDefault() ?? string.Empty;
        }
        catch { }
    }
}

public sealed class QuoteMeasure(RainmeterIniSection s) : RainmeterMeasure(s)
{
    private readonly Random _rng = new();

    protected override void UpdateCore(RainmeterMeasureContext ctx)
    {
        string path = ctx.Config.MakePathAbsolute(Section.GetString("PathName", ""));
        if (!File.Exists(path)) return;
        try
        {
            var lines = File.ReadAllLines(path).Where(l => !string.IsNullOrWhiteSpace(l)).ToArray();
            if (lines.Length > 0)
            {
                StringValue = lines[_rng.Next(lines.Length)];
            }
        }
        catch { }
    }
}

public sealed class LoopMeasure(RainmeterIniSection s) : RainmeterMeasure(s)
{
    private double _current;
    private bool _initialized;

    protected override void UpdateCore(RainmeterMeasureContext ctx)
    {
        double start = RainmeterMathParser.Evaluate(Section.GetString("StartValue", "1"), 1);
        double end = RainmeterMathParser.Evaluate(Section.GetString("EndValue", "100"), 100);
        double inc = RainmeterMathParser.Evaluate(Section.GetString("Increment", "1"), 1);
        bool loop = Section.GetString("LoopCount", "0") == "0";

        if (!_initialized)
        {
            _current = start;
            _initialized = true;
        }
        else
        {
            _current += inc;
            if ((inc > 0 && _current > end) || (inc < 0 && _current < end))
            {
                _current = loop ? start : end;
            }
        }

        NumberValue = _current;
        StringValue = _current.ToString(CultureInfo.InvariantCulture);
    }

    public override void ExecuteCommand(string args, RainmeterMeasureContext ctx)
    {
        if (args.Equals("Reset", StringComparison.OrdinalIgnoreCase))
        {
            _initialized = false;
        }
    }
}

public sealed class WebParserMeasure(RainmeterIniSection s) : RainmeterMeasure(s)
{
    private readonly Dictionary<string, string> _captures = new(StringComparer.OrdinalIgnoreCase);
    private string _rawPayload = string.Empty;
    private DateTimeOffset _lastFetch = DateTimeOffset.MinValue;

    public void ParsePayloadForTest(string rawPayload)
    {
        _rawPayload = rawPayload;
        ExtractValues();
    }

    protected override void UpdateCore(RainmeterMeasureContext ctx)
    {
        string url = ctx.Config.ReplaceVariables(Section.GetString("Url", ""), ctx.SectionValueResolver);
        if (string.IsNullOrWhiteSpace(url)) return;

        int updateRateSec = int.TryParse(Section.GetString("UpdateRate", "600"), out int r) ? Math.Max(10, r) : 600;
        if ((DateTimeOffset.UtcNow - _lastFetch).TotalSeconds < updateRateSec && !string.IsNullOrEmpty(_rawPayload))
        {
            return;
        }

        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && ctx.AllowNetworkDomain is not null && !ctx.AllowNetworkDomain(uri.Host))
        {
            StringValue = "Blocked by network policy";
            return;
        }

        try
        {
            _rawPayload = ctx.HttpClient.GetStringAsync(url).GetAwaiter().GetResult();
            _lastFetch = DateTimeOffset.UtcNow;
            ExtractValues();
            if (Section.TryGetString("FinishAction", out var finish))
            {
                ctx.ExecuteBang?.Invoke(finish);
            }
        }
        catch
        {
            if (Section.TryGetString("OnConnectErrorAction", out var errAct))
            {
                ctx.ExecuteBang?.Invoke(errAct);
            }
        }
    }

    private void ExtractValues()
    {
        _captures.Clear();

        // Rainmeter 5.0 JSON extraction support via JsonPath option.
        if (Section.TryGetString("JsonPath", out var jsonPath) && !string.IsNullOrWhiteSpace(jsonPath))
        {
            string? extracted = ExtractJsonPath(_rawPayload, jsonPath);
            if (extracted is not null)
            {
                _captures["1"] = extracted;
                StringValue = extracted;
                NumberValue = double.TryParse(extracted, NumberStyles.Any, CultureInfo.InvariantCulture, out double d) ? d : 0;
                return;
            }
        }

        if (Section.TryGetString("RegExp", out var regex) && !string.IsNullOrWhiteSpace(regex))
        {
            try
            {
                var match = Regex.Match(_rawPayload, regex, RegexOptions.Singleline | RegexOptions.IgnoreCase);
                if (match.Success)
                {
                    for (int i = 1; i < match.Groups.Count; i++)
                    {
                        _captures[i.ToString(CultureInfo.InvariantCulture)] = match.Groups[i].Value;
                    }

                    string idx = Section.GetString("StringIndex", "1");
                    StringValue = _captures.TryGetValue(idx, out var v) ? v : match.Value;
                    NumberValue = double.TryParse(StringValue, NumberStyles.Any, CultureInfo.InvariantCulture, out double d) ? d : 0;
                }
            }
            catch { }
        }
        else
        {
            StringValue = _rawPayload;
        }
    }

    public static string? ExtractJsonPath(string json, string path)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var current = doc.RootElement;
            string cleaned = path.Trim().TrimStart('$', '.');
            foreach (var segment in cleaned.Split('.', StringSplitOptions.RemoveEmptyEntries))
            {
                int bracket = segment.IndexOf('[');
                if (bracket >= 0 && segment.EndsWith(']'))
                {
                    string prop = segment[..bracket];
                    string idxStr = segment[(bracket + 1)..^1];
                    if (!string.IsNullOrEmpty(prop) && !current.TryGetProperty(prop, out current))
                    {
                        return null;
                    }
                    if (!int.TryParse(idxStr, out int idx) || current.ValueKind != JsonValueKind.Array || idx < 0 || idx >= current.GetArrayLength())
                    {
                        return null;
                    }
                    current = current[idx];
                }
                else
                {
                    if (!current.TryGetProperty(segment, out current))
                    {
                        return null;
                    }
                }
            }

            return current.ValueKind == JsonValueKind.String ? current.GetString() : current.ToString();
        }
        catch
        {
            return null;
        }
    }

    public override string? GetSubValue(string index) =>
        _captures.TryGetValue(index, out var val) ? val : base.GetSubValue(index);
}

public sealed class RunCommandMeasure(RainmeterIniSection s) : RainmeterMeasure(s)
{
    public bool WasBlockedBySecurityPolicy { get; private set; }

    protected override void UpdateCore(RainmeterMeasureContext ctx) { }

    public override void ExecuteCommand(string args, RainmeterMeasureContext ctx)
    {
        if (!args.Equals("Run", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        string program = Section.GetString("Program", "");
        string parameter = Section.GetString("Parameter", "");
        if (string.IsNullOrWhiteSpace(program))
        {
            return;
        }

        if (ctx.ApproveRunCommand is null || !ctx.ApproveRunCommand(program, parameter))
        {
            WasBlockedBySecurityPolicy = true;
            StringValue = "Blocked pending RunCommand approval";
            return;
        }

        WasBlockedBySecurityPolicy = false;
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo(program, parameter)
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var proc = System.Diagnostics.Process.Start(psi);
            if (proc is not null)
            {
                StringValue = proc.StandardOutput.ReadToEnd().Trim();
                proc.WaitForExit(3000);
            }
        }
        catch (Exception ex)
        {
            StringValue = ex.Message;
        }
    }
}

public sealed class WifiStatusMeasure(RainmeterIniSection s) : RainmeterMeasure(s)
{
    protected override void UpdateCore(RainmeterMeasureContext ctx)
    {
        var wifi = ctx.Hardware?.NetworkAdapters.FirstOrDefault(a => a.IsWireless && a.IsConnected);
        if (wifi is null)
        {
            NumberValue = 0;
            StringValue = "Disconnected";
            return;
        }

        string type = Section.GetString("WiFiInfoType", "Quality").ToLowerInvariant();
        if (type == "ssid")
        {
            StringValue = wifi.WifiSsid ?? string.Empty;
        }
        else
        {
            NumberValue = wifi.WifiSignalPercent ?? 0;
            StringValue = $"{NumberValue:F0}";
        }
    }
}

public sealed class CoreTempMeasure(RainmeterIniSection s) : RainmeterMeasure(s)
{
    protected override void UpdateCore(RainmeterMeasureContext ctx)
    {
        double? temp = ctx.Hardware?.Cpu.TemperatureCelsius;
        NumberValue = temp ?? 0;
        StringValue = temp.HasValue ? $"{temp.Value:F0}" : "Unavailable";
    }
}

public sealed class ProcessMeasure(RainmeterIniSection s) : RainmeterMeasure(s)
{
    protected override void UpdateCore(RainmeterMeasureContext ctx)
    {
        string procName = Path.GetFileNameWithoutExtension(Section.GetString("ProcessName", ""));
        if (string.IsNullOrWhiteSpace(procName)) return;
        bool running = System.Diagnostics.Process.GetProcessesByName(procName).Length > 0;
        NumberValue = running ? 1 : -1;
        StringValue = running ? "1" : "-1";
    }
}

public sealed class StubSafeMeasure(RainmeterIniSection s) : RainmeterMeasure(s)
{
    protected override void UpdateCore(RainmeterMeasureContext ctx) { }
}
