using System.Text.Json;
using System.Xml.Linq;
using UniverseWidgets.Core.Models;
using UniverseWidgets.Platform.Architecture;
using Xunit;

namespace UniverseWidgets.Tests.Architecture;

public sealed class ArchitectureAndPeTests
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

    [Theory]
    [InlineData(PeArchitectureInspector.MachineX86, CpuArchitecture.X86)]
    [InlineData(PeArchitectureInspector.MachineX64, CpuArchitecture.X64)]
    [InlineData(PeArchitectureInspector.MachineArm64, CpuArchitecture.Arm64)]
    [InlineData(PeArchitectureInspector.MachineArm64Ec, CpuArchitecture.Arm64Ec)]
    public void PeInspector_ReadsExactMachineType(ushort machine, CpuArchitecture expected)
    {
        var pe = new byte[128];
        pe[0] = (byte)'M';
        pe[1] = (byte)'Z';
        BitConverter.GetBytes(64u).CopyTo(pe, 0x3C);
        pe[64] = (byte)'P';
        pe[65] = (byte)'E';
        BitConverter.GetBytes(machine).CopyTo(pe, 68);

        using var ms = new MemoryStream(pe);
        Assert.Equal(expected, PeArchitectureInspector.InspectStream(ms));
    }

    [Fact]
    public void DefaultConfigs_AreValidJsonWithSchemaVersion()
    {
        string root = FindRepoRoot();
        string defaultsDir = Path.Combine(root, "config", "defaults");
        var files = Directory.GetFiles(defaultsDir, "*.json");
        Assert.True(files.Length >= 6);

        foreach (var file in files)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            Assert.True(doc.RootElement.TryGetProperty("schemaVersion", out var sv), $"{file} missing schemaVersion");
            Assert.True(sv.GetInt32() >= 1);
        }
    }

    [Fact]
    public void CoreProject_HasZeroProjectReferences()
    {
        string root = FindRepoRoot();
        var doc = XDocument.Load(Path.Combine(root, "src", "UniverseWidgets.Core", "UniverseWidgets.Core.csproj"));
        Assert.DoesNotContain(doc.Descendants(), e => e.Name.LocalName == "ProjectReference");
    }

    [Fact]
    public void CentralPackageManagement_NoInlinePackageVersions()
    {
        string root = FindRepoRoot();
        foreach (var csproj in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories))
        {
            var doc = XDocument.Load(csproj);
            foreach (var pr in doc.Descendants().Where(e => e.Name.LocalName == "PackageReference"))
            {
                Assert.Null(pr.Attribute("Version"));
            }
        }
    }

    [Fact]
    public void SignPathConfigs_AndApplicationIcon_ArePresentAndValid()
    {
        string root = FindRepoRoot();
        string innerPath = Path.Combine(root, "config", "signpath", "artifact-configuration-inner.xml");
        string installerPath = Path.Combine(root, "config", "signpath", "artifact-configuration-installer.xml");
        string policyPath = Path.Combine(root, "CODE_SIGNING_POLICY.md");
        string iconPath = Path.Combine(root, "assets", "icons", "universe-widgets.ico");

        Assert.True(File.Exists(iconPath));
        Assert.True(new FileInfo(iconPath).Length > 100);

        XNamespace sp = "http://signpath.io/artifact-configuration/v1";
        foreach (var xmlPath in new[] { innerPath, installerPath })
        {
            var doc = XDocument.Load(xmlPath);
            Assert.Equal(sp + "artifact-configuration", doc.Root?.Name);
            var peSet = doc.Descendants(sp + "pe-file-set").Single();
            Assert.Equal("Universe Widgets By CatsBlock", peSet.Attribute("product-name")?.Value);
            Assert.Equal("CatsBlock Corporation", peSet.Attribute("company-name")?.Value);
            Assert.Contains(doc.Descendants(sp + "authenticode-sign"), _ => true);
        }

        string policy = File.ReadAllText(policyPath);
        Assert.Contains("Free code signing provided by SignPath.io, certificate by SignPath Foundation", policy);
    }
}
