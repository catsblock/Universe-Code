using System.IO;
using System.IO.Compression;
using System.Text;
using UniverseWidgets.Core.Contracts;
using UniverseWidgets.SkinManager.Import;

namespace UniverseWidgets.SkinManager.Packager;

public sealed record SkinPackagerResult(bool Success, string Message, PackageInspectionReport? ValidationReport);

public sealed class RmskinPackager
{
    public SkinPackagerResult CreatePackage(SkinPackagerRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return new SkinPackagerResult(false, "Package name is required.", null);
        }

        if (!Directory.Exists(request.SkinSourceFolder))
        {
            return new SkinPackagerResult(false, $"Skin source folder not found: {request.SkinSourceFolder}", null);
        }

        string fullOutput = Path.GetFullPath(request.OutputFilePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullOutput)!);
        if (File.Exists(fullOutput))
        {
            File.Delete(fullOutput);
        }

        try
        {
            using (var fs = new FileStream(fullOutput, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                using (var archive = new ZipArchive(fs, ZipArchiveMode.Create, leaveOpen: true))
                {
                    var iniEntry = archive.CreateEntry("RMSKIN.ini", CompressionLevel.Optimal);
                    using (var writer = new StreamWriter(iniEntry.Open(), new UTF8Encoding(false)))
                    {
                        writer.Write(BuildRmskinIni(request));
                    }

                    if (!string.IsNullOrWhiteSpace(request.HeaderBitmapPath) && File.Exists(request.HeaderBitmapPath))
                    {
                        archive.CreateEntryFromFile(request.HeaderBitmapPath, "RMSKIN.bmp", CompressionLevel.Optimal);
                    }

                    AddFolderEntries(archive, request.SkinSourceFolder, $"Skins/{request.SkinRootName}");

                    foreach (var layoutPath in request.LayoutFiles.Where(File.Exists))
                    {
                        string layoutName = new DirectoryInfo(Path.GetDirectoryName(layoutPath)!).Name;
                        archive.CreateEntryFromFile(layoutPath, $"Layouts/{layoutName}/Rainmeter.ini", CompressionLevel.Optimal);
                    }

                    foreach (var (dllName, pair) in request.Plugins)
                    {
                        if (!string.IsNullOrWhiteSpace(pair.Dll32) && File.Exists(pair.Dll32))
                        {
                            archive.CreateEntryFromFile(pair.Dll32, $"Plugins/32bit/{dllName}", CompressionLevel.Optimal);
                        }
                        if (!string.IsNullOrWhiteSpace(pair.Dll64) && File.Exists(pair.Dll64))
                        {
                            archive.CreateEntryFromFile(pair.Dll64, $"Plugins/64bit/{dllName}", CompressionLevel.Optimal);
                        }
                    }
                }

                long zipLength = fs.Length;
                RmskinFooter.Write(fs, zipLength, flags: 0);
                fs.Flush();
            }

            var validation = RmskinPackageValidator.InspectRmskin(fullOutput);
            if (!validation.IsValidPackage)
            {
                return new SkinPackagerResult(false, $"Validation failed after packaging: {validation.ValidationError}", validation);
            }

            return new SkinPackagerResult(true, $"Created and validated '{Path.GetFileName(fullOutput)}'.", validation);
        }
        catch (Exception ex)
        {
            if (File.Exists(fullOutput))
            {
                try { File.Delete(fullOutput); } catch { }
            }
            return new SkinPackagerResult(false, $"Packaging error: {ex.Message}", null);
        }
    }

    private static string BuildRmskinIni(SkinPackagerRequest req)
    {
        var sb = new StringBuilder();
        sb.AppendLine("[rmskin]");
        sb.AppendLine($"Name={req.Name}");
        sb.AppendLine($"Author={req.Author}");
        sb.AppendLine($"Version={req.Version}");
        if (!string.IsNullOrWhiteSpace(req.License))
        {
            sb.AppendLine($"License={req.License}");
        }
        sb.AppendLine($"MinimumRainmeter={req.MinimumRainmeter}");
        if (!string.IsNullOrWhiteSpace(req.LoadTarget))
        {
            sb.AppendLine($"LoadType={(req.LoadIsLayout ? "Layout" : "Skin")}");
            sb.AppendLine($"Load={req.LoadTarget}");
        }
        if (req.MergeSkins)
        {
            sb.AppendLine("MergeSkins=1");
        }
        else if (req.VariableFiles.Count > 0)
        {
            sb.AppendLine($"VariableFiles={string.Join("|", req.VariableFiles)}");
        }

        return sb.ToString();
    }

    private static void AddFolderEntries(ZipArchive archive, string sourceDir, string zipPrefix)
    {
        foreach (var file in Directory.EnumerateFiles(sourceDir, "*", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(sourceDir, file).Replace('\\', '/');
            archive.CreateEntryFromFile(file, $"{zipPrefix}/{rel}", CompressionLevel.Optimal);
        }
    }
}
