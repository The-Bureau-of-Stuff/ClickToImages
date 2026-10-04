using System.Text.RegularExpressions;

namespace ClickToImages.Core.Tests;

// The C++ and C# lists sit on either side of a language boundary, so nothing at build time keeps
// them equal. The C++ one can't be loaded from C#, so it is read as source text; the C# one is the
// compiled list. A mismatch means the menu shows for files the app then rejects, or hides for
// files it would accept.
public class SupportedExtensionsSyncTests
{
    [Fact]
    public void ShellExtensionAndCoreListTheSameExtensions()
    {
        string[] cppExtensions = ReadShellExtensionList();

        Assert.NotEmpty(cppExtensions);
        Assert.Equal(
            cppExtensions.OrderBy(x => x, StringComparer.Ordinal),
            SupportedExtensions.All.OrderBy(x => x, StringComparer.Ordinal));
    }

    private static string[] ReadShellExtensionList()
    {
        string path = Path.Combine(FindRepoRoot(), "src", "ClickToImages.ShellExtension", "SupportedExtensions.h");
        string source = File.ReadAllText(path);

        Match arrayLiteral = Regex.Match(source, @"SupportedExtensions\s*=\s*\{(?<items>[^}]*)\}");
        Assert.True(arrayLiteral.Success, $"Could not find the SupportedExtensions array literal in {path}");

        return Regex.Matches(arrayLiteral.Groups["items"].Value, "L\"([^\"]+)\"")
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
