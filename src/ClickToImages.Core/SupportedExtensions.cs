namespace ClickToImages.Core;

// The files the app and CLI will accept; nothing filters on it until M1/M2 (spec §6) wire it in.
// ShellExtension/SupportedExtensions.h holds the same list for the context menu's visibility gate;
// SupportedExtensionsSyncTests fails `dotnet test` (not the build) if they drift.
public static class SupportedExtensions
{
    public static readonly IReadOnlyList<string> All =
    [
        ".pdf",
    ];
}
