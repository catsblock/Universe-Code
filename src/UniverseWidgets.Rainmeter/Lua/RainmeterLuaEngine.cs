using System.IO;
using MoonSharp.Interpreter;
using UniverseWidgets.Application.Services;
using UniverseWidgets.Core.Models;
using UniverseWidgets.Rainmeter.Configuration;
using UniverseWidgets.Rainmeter.Measures;

namespace UniverseWidgets.Rainmeter.Lua;

public sealed class RainmeterLuaEngine
{
    private readonly Script _script;
    private readonly RainmeterSkinConfig _config;
    private readonly RainmeterIniSection _selfSection;
    private readonly Func<string, RainmeterMeasure?> _getMeasure;
    private readonly Action<string> _executeBang;

    public string ScriptPath { get; }
    public string Sha256Digest { get; }

    public RainmeterLuaEngine(
        string scriptPath,
        RainmeterSkinConfig config,
        RainmeterIniSection selfSection,
        Func<string, RainmeterMeasure?> getMeasure,
        Action<string> executeBang)
    {
        ScriptPath = Path.GetFullPath(scriptPath);
        _config = config;
        _selfSection = selfSection;
        _getMeasure = getMeasure;
        _executeBang = executeBang;
        Sha256Digest = File.Exists(ScriptPath) ? SecurityPolicyService.ComputeSha256File(ScriptPath) : string.Empty;

        _script = new Script(CoreModules.Preset_SoftSandbox);
        _script.Options.DebugPrint = _ => { };
        RegisterRainmeterBindings();
    }

    public static bool CanLoad(string scriptPath, bool requireApproval, Core.Interfaces.ISecurityPolicyService policy)
    {
        if (!File.Exists(scriptPath))
        {
            return false;
        }

        if (!requireApproval)
        {
            return true;
        }

        string digest = SecurityPolicyService.ComputeSha256File(scriptPath);
        return policy.IsApproved(SecurityPermissionKind.LuaScript, Path.GetFullPath(scriptPath), digest);
    }

    public void LoadAndInitialize()
    {
        string source = File.ReadAllText(ScriptPath);
        _script.DoString(source);
        CallIfExists("Initialize");
    }

    public DynValue? Update() => CallIfExists("Update");

    public void FinalizeScript() => CallIfExists("Finalize");

    public DynValue? InvokeFunction(string functionName, params object[] args)
    {
        var fn = _script.Globals.Get(functionName);
        if (fn.Type != DataType.Function)
        {
            return null;
        }

        return _script.Call(fn, args);
    }

    private DynValue? CallIfExists(string name)
    {
        var fn = _script.Globals.Get(name);
        return fn.Type == DataType.Function ? _script.Call(fn) : null;
    }

    private void RegisterRainmeterBindings()
    {
        var skin = new Table(_script);
        skin["Bang"] = (Action<string>)(bang => _executeBang(bang));
        skin["GetVariable"] = (Func<string, string, string>)((name, def) =>
            _config.Variables.TryGetValue(name, out var val) ? val : def);
        skin["ReplaceVariables"] = (Func<string, string>)(input => _config.ReplaceVariables(input));
        skin["MakePathAbsolute"] = (Func<string, string>)(path => _config.MakePathAbsolute(path));
        skin["ParseFormula"] = (Func<string, double>)(expr => RainmeterMathParser.Evaluate(expr));
        skin["GetMeasure"] = (Func<string, Table?>)(name =>
        {
            var m = _getMeasure(name);
            if (m is null) return null;
            var tbl = new Table(_script);
            tbl["GetName"] = (Func<string>)(() => m.Name);
            tbl["GetValue"] = (Func<double>)(() => m.NumberValue);
            tbl["GetStringValue"] = (Func<string>)(() => m.StringValue);
            tbl["GetMinValue"] = (Func<double>)(() => m.MinValue);
            tbl["GetMaxValue"] = (Func<double>)(() => m.MaxValue);
            tbl["Disable"] = (Action)(() => m.IsDisabled = true);
            tbl["Enable"] = (Action)(() => m.IsDisabled = false);
            return tbl;
        });

        var self = new Table(_script);
        self["GetName"] = (Func<string>)(() => _selfSection.Name);
        self["GetOption"] = (Func<string, string, string>)((key, def) => _selfSection.GetString(key, def));
        self["GetNumberOption"] = (Func<string, double, double>)((key, def) =>
            RainmeterMathParser.Evaluate(_selfSection.GetString(key), def));

        // Rainmeter 5.0 UTF-8 Lua helpers.
        var utf8 = new Table(_script);
        utf8["len"] = (Func<string, int>)(s => new System.Globalization.StringInfo(s ?? string.Empty).LengthInTextElements);
        utf8["lower"] = (Func<string, string>)(s => (s ?? string.Empty).ToLowerInvariant());
        utf8["upper"] = (Func<string, string>)(s => (s ?? string.Empty).ToUpperInvariant());
        utf8["reverse"] = (Func<string, string>)(s =>
        {
            var enumerator = System.Globalization.StringInfo.GetTextElementEnumerator(s ?? string.Empty);
            var elems = new List<string>();
            while (enumerator.MoveNext()) elems.Add(enumerator.GetTextElement());
            elems.Reverse();
            return string.Concat(elems);
        });
        utf8["sub"] = (Func<string, int, int?, string>)((s, i, j) =>
        {
            var info = new System.Globalization.StringInfo(s ?? string.Empty);
            int start = Math.Max(0, i - 1);
            if (start >= info.LengthInTextElements) return string.Empty;
            int end = j.HasValue ? Math.Min(info.LengthInTextElements, j.Value) : info.LengthInTextElements;
            int len = Math.Max(0, end - start);
            return info.SubstringByTextElements(start, len);
        });

        _script.Globals["SKIN"] = skin;
        _script.Globals["SELF"] = self;
        _script.Globals["utf8"] = utf8;
    }
}
