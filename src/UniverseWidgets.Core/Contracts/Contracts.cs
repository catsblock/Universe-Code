namespace UniverseWidgets.Core.Contracts;

public sealed record ValidationResult(bool IsValid, IReadOnlyList<string> Errors)
{
    public static readonly ValidationResult Success = new(true, Array.Empty<string>());

    public static ValidationResult Failure(params string[] errors) => new(false, errors);
    public static ValidationResult Failure(IReadOnlyList<string> errors) => new(false, errors);
}

public sealed record PackageInspectionReport(
    string SourcePath,
    string PackageFormat,
    bool IsValidPackage,
    string? ValidationError,
    string Name,
    string Author,
    string Version,
    string MinimumRainmeter,
    string? LoadType,
    string? LoadTarget,
    bool MergeSkins,
    IReadOnlyList<string> VariableFiles,
    IReadOnlyList<string> Skins,
    IReadOnlyList<string> Layouts,
    IReadOnlyList<string> LuaScripts,
    IReadOnlyList<string> NativePlugins,
    IReadOnlyList<string> RunCommandEntries,
    IReadOnlyList<string> WebParserUrls,
    IReadOnlyList<string> Fonts,
    IReadOnlyList<string> Warnings,
    long TotalUncompressedBytes,
    int EntryCount);

public sealed record SkinPackagerRequest(
    string Name,
    string Author,
    string Version,
    string License,
    string SkinRootName,
    string SkinSourceFolder,
    string OutputFilePath,
    string? HeaderBitmapPath,
    string MinimumRainmeter,
    bool MergeSkins,
    bool LoadIsLayout,
    string? LoadTarget,
    IReadOnlyList<string> VariableFiles,
    IReadOnlyList<string> LayoutFiles,
    IReadOnlyDictionary<string, (string? Dll32, string? Dll64)> Plugins);
