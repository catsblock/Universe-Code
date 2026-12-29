using System.IO;
using System.Windows.Media;
using UniverseWidgets.Windows.Shell;

namespace UniverseWidgets.SkinManager.Explorer;

public sealed class SkinExplorerNode
{
    public string Name { get; init; } = string.Empty;
    public string FullPath { get; init; } = string.Empty;
    public bool IsDirectory { get; init; }
    public long SizeBytes { get; init; }
    public DateTime LastWriteUtc { get; init; }
    public string Extension { get; init; } = string.Empty;
    public ImageSource? Icon { get; init; }
    public List<SkinExplorerNode> Children { get; } = new();
}

public static class SkinExplorerService
{
    public static IReadOnlyList<SkinExplorerNode> BuildTree(string skinsRoot, WindowsShellIconProvider? iconProvider = null, string? filter = null)
    {
        if (!Directory.Exists(skinsRoot))
        {
            return Array.Empty<SkinExplorerNode>();
        }

        var rootNodes = new List<SkinExplorerNode>();
        foreach (var dir in Directory.EnumerateDirectories(skinsRoot).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            var node = BuildNode(dir, iconProvider, filter);
            if (node is not null)
            {
                rootNodes.Add(node);
            }
        }

        return rootNodes;
    }

    private static SkinExplorerNode? BuildNode(string directory, WindowsShellIconProvider? icons, string? filter)
    {
        var di = new DirectoryInfo(directory);
        var node = new SkinExplorerNode
        {
            Name = di.Name,
            FullPath = di.FullName,
            IsDirectory = true,
            LastWriteUtc = di.LastWriteTimeUtc,
            Icon = icons?.GetFolderIcon(expanded: false, large: false)
        };

        foreach (var sub in Directory.EnumerateDirectories(directory).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            var child = BuildNode(sub, icons, filter);
            if (child is not null)
            {
                node.Children.Add(child);
            }
        }

        foreach (var file in Directory.EnumerateFiles(directory).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var fi = new FileInfo(file);
            if (!string.IsNullOrWhiteSpace(filter) &&
                !fi.Name.Contains(filter, StringComparison.OrdinalIgnoreCase) &&
                !di.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            node.Children.Add(new SkinExplorerNode
            {
                Name = fi.Name,
                FullPath = fi.FullName,
                IsDirectory = false,
                SizeBytes = fi.Length,
                LastWriteUtc = fi.LastWriteTimeUtc,
                Extension = fi.Extension.ToLowerInvariant(),
                Icon = icons?.GetFileOrPathIcon(fi.FullName, large: false)
            });
        }

        if (!string.IsNullOrWhiteSpace(filter) &&
            node.Children.Count == 0 &&
            !di.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return node;
    }

    public static IReadOnlyList<string> InspectSkinDependencies(string iniPath)
    {
        if (!File.Exists(iniPath))
        {
            return Array.Empty<string>();
        }

        var deps = new List<string>();
        var text = File.ReadAllText(iniPath);
        foreach (var raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.StartsWith("@Include", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("ScriptFile=", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("Plugin=", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("ImageName=", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("FontFace=", StringComparison.OrdinalIgnoreCase))
            {
                deps.Add(line);
            }
        }

        return deps;
    }
}
