using System.Text.RegularExpressions;

namespace ClickToImages.Core.Tests;

// The C++ and C# lists sit on either side of a language boundary, so nothing at build time keeps
// them equal. Both are read as source text: the C++ one can't be loaded from C# at all. A mismatch
// means the menu shows for files the app then rejects, or hides for files it would accept.
public class SupportedExtensionsSyncTests
{
    [Fact]
    public void ShellExtensionAndCoreListTheSameExtensions()
    {
        string[] cppExtensions = ReadShellExtensionList();

        Assert.NotEmpty(cppExtensions);
        Assert.Equal(
            cppExtensions.OrderBy(x => x, StringComparer.Ordinal),
            ReadCoreList().OrderBy(x => x, StringComparer.Ordinal));
    }

    // Guards the text parse, not the lists: a commented-out entry (// ".tif",) still matches the
    // regex but isn't compiled, so the test above would pass against a list the app doesn't have.
    [Fact]
    public void ParsedCoreListMatchesTheCompiledOne()
    {
        Assert.Equal(SupportedExtensions.All, ReadCoreList());
    }

    private static string[] ReadShellExtensionList() => ExtractQuotedItems(
        Path.Combine(FindRepoRoot(), "src", "ClickToImages.ShellExtension", "SupportedExtensions.h"),
        @"SupportedExtensions\s*=\s*\{(?<items>[^}]*)\}",
        "L\"([^\"]+)\"");

    private static string[] ReadCoreList() => ExtractQuotedItems(
        Path.Combine(FindRepoRoot(), "src", "ClickToImages.Core", "SupportedExtensions.cs"),
        @"All\s*=\s*\[(?<items>[^\]]*)\]",
        "\"([^\"]+)\"");

    private static string[] ExtractQuotedItems(string path, string arrayLiteralPattern, string quotedItemPattern)
    {
        string source = File.ReadAllText(path);

        Match arrayLiteral = Regex.Match(source, arrayLiteralPattern);
        Assert.True(arrayLiteral.Success, $"Could not find the array literal in {path}");

        return Regex.Matches(arrayLiteral.Groups["items"].Value, quotedItemPattern)
            .Select(m => m.Groups[1].Value)
            .ToArray();
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ClickToImages.sln")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }
}
