using System.IO;
using UniverseWidgets.Rainmeter.Compatibility;
using UniverseWidgets.Rainmeter.Configuration;
using UniverseWidgets.Rainmeter.Lua;
using UniverseWidgets.Rainmeter.Measures;
using UniverseWidgets.Rainmeter.Meters;
using UniverseWidgets.Rainmeter.RuntimeHost;
using Xunit;

namespace UniverseWidgets.Tests.RainmeterCompatibility;

public sealed class RainmeterCompatibilityTests
{
    [Theory]
    [InlineData("2 + 3 * 4", 14)]
    [InlineData("(10 + 5) * 2", 30)]
    [InlineData("2 ^ 8", 256)]
    [InlineData("(5 > 3) ? 42 : 7", 42)]
    [InlineData("Clamp(150, 0, 100)", 100)]
    [InlineData("Round(Sqrt(16) + PI, 2)", 7.14)]
    public void MathParser_EvaluatesRainmeterFormulas(string formula, double expected)
    {
        Assert.True(RainmeterMathParser.TryEvaluate(formula, out double actual));
        Assert.Equal(expected, actual, 2);
    }

    [Fact]
    public void IniParser_ResolvesIncludeVariablesAndMeterStyle()
    {
        string temp = Path.Combine(Path.GetTempPath(), $"uw-rm-{Guid.NewGuid():N}");
        try
        {
            string res = Path.Combine(temp, "MySkin", "@Resources");
            Directory.CreateDirectory(res);
            File.WriteAllText(Path.Combine(res, "Vars.inc"), "[Variables]\r\nAccent=91,155,248,255\r\n");

            string ini = Path.Combine(temp, "MySkin", "Clock.ini");
            File.WriteAllText(ini, """
                [Variables]
                @Include=#@#Vars.inc
                Label=Hello

                [StyleText]
                FontSize=16
                FontColor=#Accent#

                [MeterHello]
                Meter=String
                MeterStyle=StyleText
                Text=#Label# World
                """);

            var config = RainmeterIniParser.ParseFile(ini, temp, temp);
            var meter = config.GetSection("MeterHello");
            Assert.NotNull(meter);
            Assert.Equal("16", meter!.GetString("FontSize"));
            Assert.Equal("Hello World", config.ReplaceVariables(meter.GetString("Text")));
        }
        finally
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void WebParser_ExtractsRainmeter5JsonPath()
    {
        var sec = new RainmeterIniSection("MeasureWeather");
        sec.SetOption("Measure", "WebParser");
        sec.SetOption("JsonPath", "$.current.temperature");
        var measure = new WebParserMeasure(sec);
        measure.ParsePayloadForTest("""{"current":{"temperature":24.5}}""");
        Assert.Equal("24.5", measure.StringValue);
        Assert.Equal(24.5, measure.NumberValue);
    }

    [Fact]
    public void RunCommand_IsBlockedWithoutApproval()
    {
        var sec = new RainmeterIniSection("MeasureCmd");
        sec.SetOption("Measure", "RunCommand");
        sec.SetOption("Program", "cmd.exe");
        sec.SetOption("Parameter", "/c echo hi");
        var measure = new RunCommandMeasure(sec);
        var ctx = new RainmeterMeasureContext
        {
            Config = new RainmeterSkinConfig(Path.Combine(Path.GetTempPath(), "dummy.ini"), Path.GetTempPath(), Path.GetTempPath()),
            ApproveRunCommand = (_, _) => false
        };
        measure.ExecuteCommand("Run", ctx);
        Assert.True(measure.WasBlockedBySecurityPolicy);
    }

    [Fact]
    public void BangExecutor_ParsesChainedBangsAndMutatesVariables()
    {
        var bangs = RainmeterBangExecutor.ParseBangs("[!SetVariable Foo Bar][!Log \"Done\"]");
        Assert.Equal(2, bangs.Count);

        var cfg = new RainmeterSkinConfig(Path.Combine(Path.GetTempPath(), "b.ini"), Path.GetTempPath(), Path.GetTempPath());
        var exec = new RainmeterBangExecutor();
        Assert.True(exec.Execute(bangs[0], cfg));
        Assert.Equal("Bar", cfg.Variables["Foo"]);
    }

    [Fact]
    public void LuaEngine_ExecutesInitializeUpdateAndUtf8Helpers()
    {
        string temp = Path.Combine(Path.GetTempPath(), $"uw-lua-{Guid.NewGuid():N}.lua");
        try
        {
            File.WriteAllText(temp, """
                function Initialize()
                    greeting = utf8.upper("olá")
                end
                function Update()
                    return SKIN:ParseFormula("10 + 5") .. ":" .. greeting .. ":" .. SELF:GetName()
                end
                """);

            var cfg = new RainmeterSkinConfig(temp, Path.GetTempPath(), Path.GetTempPath());
            var self = new RainmeterIniSection("MeasureScript");
            var engine = new RainmeterLuaEngine(temp, cfg, self, _ => null, _ => { });
            engine.LoadAndInitialize();
            var result = engine.Update();
            Assert.NotNull(result);
            Assert.Equal("15:OLÁ:MeasureScript", result!.String);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    [Fact]
    public void SvgMeter_ParsesVectorPathSuccessfully()
    {
        var group = SvgMeter.ParseSvgContent("<svg viewBox=\"0 0 24 24\"><rect x=\"2\" y=\"2\" width=\"20\" height=\"20\" fill=\"#5B9BF8\"/></svg>");
        Assert.NotNull(group);
        Assert.Single(group!.Children);
    }

    [Fact]
    public void CompatibilityMatrix_AndFactoryLists_ArePopulated()
    {
        Assert.True(RainmeterMeasureFactory.DocumentedMeasures.Count >= 35);
        Assert.Equal(12, RainmeterMeterFactory.DocumentedMeters.Count);
        Assert.True(RainmeterCompatibilityMatrix.Entries.Count >= 18);
    }
}
