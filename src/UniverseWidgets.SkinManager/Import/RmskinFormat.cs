using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using UniverseWidgets.Core.Contracts;
using UniverseWidgets.Rainmeter.Configuration;

namespace UniverseWidgets.SkinManager.Import;

public sealed record RmskinFooter(long ZipSize, byte Flags, string Signature)
{
    public const int ByteLength = 16;
    public static readonly byte[] MagicBytes = "RMSKIN\0"u8.ToArray();

    public static bool TryRead(Stream stream, out RmskinFooter? footer, out string error)
    {
        footer = null;
        error = string.Empty;

        if (!stream.CanSeek || stream.Length < ByteLength)
        {
            error = "File is too small to contain a valid 16-byte RMSKIN footer.";
            return false;
        }

        stream.Position = stream.Length - ByteLength;
        byte[] buf = new byte[ByteLength];
        int read = stream.Read(buf, 0, ByteLength);
        if (read != ByteLength)
        {
            error = "Failed to read the RMSKIN footer.";
            return false;
        }

        long zipSize = BitConverter.ToInt64(buf, 0);
        byte flags = buf[8];
        byte[] sigBytes = buf[9..16];

        if (!sigBytes.AsSpan().SequenceEqual(MagicBytes))
        {
            error = "Invalid RMSKIN signature. Renamed ZIP archives are not accepted as RMSKIN packages.";
            return false;
        }

        long expectedZipSize = stream.Length - ByteLength;
        if (zipSize <= 0 || zipSize != expectedZipSize)
        {
            error = $"RMSKIN footer size mismatch (expected {expectedZipSize}, got {zipSize}).";
            return false;
        }

        footer = new RmskinFooter(zipSize, flags, "RMSKIN");
        return true;
    }

    public static void Write(Stream stream, long zipSize, byte flags = 0)
    {
        stream.Position = stream.Length;
        byte[] buf = new byte[ByteLength];
        BitConverter.GetBytes(zipSize).CopyTo(buf, 0);
        buf[8] = flags;
        MagicBytes.CopyTo(buf, 9);
        stream.Write(buf, 0, ByteLength);
    }
}

public static class SafeArchivePathGuard
{
    public static string ResolveContainedPath(string destinationRoot, string archiveEntryPath)
    {
        if (string.IsNullOrWhiteSpace(archiveEntryPath))
        {
            throw new InvalidDataException("Empty archive entry path.");
        }

        string normalized = archiveEntryPath.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        if (Path.IsPathRooted(normalized))
        {
            throw new InvalidDataException($"Rejected rooted archive entry: '{archiveEntryPath}'.");
        }

        if (normalized.Contains(':', StringComparison.Ordinal))
        {
            throw new InvalidDataException($"Rejected drive or stream specifier in archive entry: '{archiveEntryPath}'.");
        }

        var segments = normalized.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
        if (segments.Any(s => s == ".."))
        {
            throw new InvalidDataException($"Rejected path traversal entry: '{archiveEntryPath}'.");
        }

        string canonicalRoot = Path.GetFullPath(destinationRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        string fullTarget = Path.GetFullPath(Path.Combine(canonicalRoot, normalized));
        if (!fullTarget.StartsWith(canonicalRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"Archive entry escapes destination root: '{archiveEntryPath}'.");
        }

        return fullTarget;
    }
}

public sealed class BoundedReadStream : Stream
{
    private readonly Stream _inner;
    private readonly long _length;
    private long _position;

    public BoundedReadStream(Stream inner, long length)
    {
        _inner = inner;
        _length = length;
        _inner.Position = 0;
    }

    public override bool CanRead => true;
    public override bool CanSeek => true;
    public override bool CanWrite => false;
    public override long Length => _length;

    public override long Position
    {
        get => _position;
        set
        {
            _position = Math.Clamp(value, 0, _length);
            _inner.Position = _position;
        }
    }

    public override void Flush() { }

    public override int Read(byte[] buffer, int offset, int count)
    {
        long remaining = _length - _position;
        if (remaining <= 0) return 0;
        int toRead = (int)Math.Min(count, remaining);
        int read = _inner.Read(buffer, offset, toRead);
        _position += read;
        return read;
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        long next = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => _position + offset,
            SeekOrigin.End => _length + offset,
            _ => _position
        };
        Position = next;
        return _position;
    }

    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}

public static class RmskinPackageValidator
{
    public static PackageInspectionReport InspectRmskin(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return Invalid(filePath, "RMSKIN", "Package file does not exist.");
        }

        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (!RmskinFooter.TryRead(fs, out var footer, out string footerError) || footer is null)
        {
            return Invalid(filePath, "RMSKIN", footerError);
        }

        try
        {
            using var slice = new BoundedReadStream(fs, footer.ZipSize);
            using var archive = new ZipArchive(slice, ZipArchiveMode.Read, leaveOpen: true);

            var iniEntry = archive.Entries.FirstOrDefault(e =>
                e.FullName.Equals("RMSKIN.ini", StringComparison.OrdinalIgnoreCase));
            if (iniEntry is null)
            {
                return Invalid(filePath, "RMSKIN", "Missing RMSKIN.ini metadata file inside package.");
            }

            string iniText;
            using (var reader = new StreamReader(iniEntry.Open(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
            {
                iniText = reader.ReadToEnd();
            }

            var meta = ParseRmskinIni(iniText);
            if (!meta.HasSection)
            {
                return Invalid(filePath, "RMSKIN", "RMSKIN.ini does not contain a valid [rmskin] section.");
            }

            var skins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var layouts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var lua = new List<string>();
            var plugins = new List<string>();
            var fonts = new List<string>();
            var runCommands = new List<string>();
            var webUrls = new List<string>();
            var warnings = new List<string>();
            long totalBytes = 0;

            foreach (var entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name)) continue;
                totalBytes += entry.Length;

                try
                {
                    _ = SafeArchivePathGuard.ResolveContainedPath(Path.GetTempPath(), entry.FullName);
                }
                catch (InvalidDataException ex)
                {
                    return Invalid(filePath, "RMSKIN", ex.Message);
                }

                string norm = entry.FullName.Replace('\\', '/');
                if (norm.StartsWith("Skins/", StringComparison.OrdinalIgnoreCase))
                {
                    var parts = norm.Split('/');
                    if (parts.Length >= 2) skins.Add(parts[1]);
                }
                else if (norm.StartsWith("Layouts/", StringComparison.OrdinalIgnoreCase))
                {
                    var parts = norm.Split('/');
                    if (parts.Length >= 2) layouts.Add(parts[1]);
                }

                string ext = Path.GetExtension(entry.Name).ToLowerInvariant();
                if (ext == ".lua") lua.Add(norm);
                else if (ext is ".dll" or ".exe") plugins.Add(norm);
                else if (ext is ".ttf" or ".otf") fonts.Add(norm);
                else if (ext is ".ini" or ".inc")
                {
                    using var sr = new StreamReader(entry.Open(), Encoding.UTF8, true);
                    string content = sr.ReadToEnd();
                    ScanSkinDirectives(content, norm, runCommands, webUrls);
                }
            }

            if (lua.Count > 0) warnings.Add($"Contains {lua.Count} Lua script(s) requiring approval before execution.");
            if (plugins.Count > 0) warnings.Add($"Contains {plugins.Count} native binary file(s) requiring approval (unsandboxed).");
            if (runCommands.Count > 0) warnings.Add($"Contains {runCommands.Count} RunCommand measure(s) requiring approval.");

            return new PackageInspectionReport(
                filePath,
                "RMSKIN",
                IsValidPackage: true,
                ValidationError: null,
                Name: meta.Name,
                Author: meta.Author,
                Version: meta.Version,
                MinimumRainmeter: meta.MinimumRainmeter,
                LoadType: meta.LoadType,
                LoadTarget: meta.Load,
                MergeSkins: meta.MergeSkins,
                VariableFiles: meta.VariableFiles,
                Skins: skins.OrderBy(s => s).ToList(),
                Layouts: layouts.OrderBy(l => l).ToList(),
                LuaScripts: lua,
                NativePlugins: plugins,
                RunCommandEntries: runCommands,
                WebParserUrls: webUrls.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                Fonts: fonts,
                Warnings: warnings,
                TotalUncompressedBytes: totalBytes,
                EntryCount: archive.Entries.Count);
        }
        catch (Exception ex)
        {
            return Invalid(filePath, "RMSKIN", $"Package inspection failed: {ex.Message}");
        }
    }

    public static void ScanSkinDirectives(string iniContent, string sourceName, List<string> runCommands, List<string> webUrls)
    {
        if (Regex.IsMatch(iniContent, @"Measure\s*=\s*RunCommand", RegexOptions.IgnoreCase))
        {
            runCommands.Add(sourceName);
        }

        foreach (Match m in Regex.Matches(iniContent, @"Url\s*=\s*(https?://[^\s\r\n]+)", RegexOptions.IgnoreCase))
        {
            webUrls.Add(m.Groups[1].Value);
        }
    }

    private static (bool HasSection, string Name, string Author, string Version, string MinimumRainmeter, string? LoadType, string? Load, bool MergeSkins, List<string> VariableFiles) ParseRmskinIni(string text)
    {
        bool inRmskin = false;
        bool hasSection = false;
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in text.Split('\n'))
        {
            string line = raw.Trim('\r', ' ', '\t');
            if (line.Length == 0 || line.StartsWith(';')) continue;
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                inRmskin = line[1..^1].Trim().Equals("rmskin", StringComparison.OrdinalIgnoreCase);
                if (inRmskin) hasSection = true;
                continue;
            }

            if (inRmskin && line.Contains('='))
            {
                int eq = line.IndexOf('=');
                dict[line[..eq].Trim()] = line[(eq + 1)..].Trim();
            }
        }

        var varFiles = dict.TryGetValue("VariableFiles", out var vf)
            ? vf.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList()
            : new List<string>();

        return (
            hasSection,
            dict.GetValueOrDefault("Name", "Unnamed Skin"),
            dict.GetValueOrDefault("Author", "Unknown"),
            dict.GetValueOrDefault("Version", "1.0.0"),
            dict.GetValueOrDefault("MinimumRainmeter", "4.5.0"),
            dict.GetValueOrDefault("LoadType"),
            dict.GetValueOrDefault("Load"),
            dict.GetValueOrDefault("MergeSkins", "0") == "1",
            varFiles);
    }

    private static PackageInspectionReport Invalid(string path, string format, string error) =>
        new(path, format, false, error, "", "", "", "", null, null, false,
            Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(),
            Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(),
            Array.Empty<string>(), Array.Empty<string>(), new[] { error }, 0, 0);
}
