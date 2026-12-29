using System.Text.Json;
using System.Text.RegularExpressions;
using UniverseWidgets.Application.Services;
using UniverseWidgets.Core.Models;
using Xunit;

namespace UniverseWidgets.Tests.Localization;

public sealed class LocalizationAndHygieneTests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Directory.Build.props")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new DirectoryNotFoundException("Repository root not found.");
    }

    [Fact]
    public void EnglishAndPortuguesePacks_HaveExactKeyParity()
    {
        string root = FindRepoRoot();
        var en = JsonSerializer.Deserialize<LanguagePackDocument>(File.ReadAllText(Path.Combine(root, "locales", "en-US", "strings.json")), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var pt = JsonSerializer.Deserialize<LanguagePackDocument>(File.ReadAllText(Path.Combine(root, "locales", "pt-BR", "strings.json")), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

        var missingInPt = en.Strings.Keys.Except(pt.Strings.Keys).ToList();
        var extraInPt = pt.Strings.Keys.Except(en.Strings.Keys).ToList();
        Assert.Empty(missingInPt);
        Assert.Empty(extraInPt);
    }

    [Fact]
    public void LocalizationService_HandlesPluralsAndRtl()
    {
        var svc = new LocalizationService();
        svc.RegisterPack(new LanguagePackDocument
        {
            Culture = "ar-SA",
            DisplayName = "Arabic",
            NativeName = "Arabic",
            IsRightToLeft = true,
            Strings = new() { ["App.Title"] = "Universe" },
            Plurals = new() { ["WidgetCount"] = new() { ["zero"] = "0", ["one"] = "1 item", ["other"] = "{0} items" } }
        });
        Assert.True(svc.SetCulture("ar-SA"));
        Assert.True(svc.IsRightToLeft);
        Assert.Equal("1 item", svc.GetPlural("WidgetCount", 1));
        Assert.Equal("5 items", svc.GetPlural("WidgetCount", 5));
    }

    [Fact]
    public void LocalesAndXaml_ContainZeroEmDashesAndZeroEmoji()
    {
        string root = FindRepoRoot();
        var emojiPattern = new Regex(@"[\uD83C-\uDBFF][\uDC00-\uDFFF]", RegexOptions.Compiled);
        var files = Directory.EnumerateFiles(Path.Combine(root, "locales"), "*.json", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(Path.Combine(root, "src"), "*.xaml", SearchOption.AllDirectories));

        foreach (var file in files)
        {
            string text = File.ReadAllText(file);
            Assert.DoesNotContain("\u2014", text);
            Assert.False(emojiPattern.IsMatch(text), $"Emoji found in {file}");
        }
    }

    [Fact]
    public void MainWindowXaml_UsesLocalizationForVisibleTextAttributes()
    {
        string root = FindRepoRoot();
        string xaml = File.ReadAllText(Path.Combine(root, "src", "UniverseWidgets.App", "Views", "MainWindow.xaml"));
        var matches = Regex.Matches(xaml, @"\b(?:Title|Header|Content|Text)=""([^""]+)""");
        var hardcoded = new List<string>();
        foreach (Match m in matches)
        {
            string val = m.Groups[1].Value;
            if (!val.StartsWith("{", StringComparison.Ordinal))
            {
                hardcoded.Add(val);
            }
        }
        Assert.Empty(hardcoded);
    }
}
