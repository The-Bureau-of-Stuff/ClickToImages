namespace ClickToImages.Core;

// The files the app and CLI accept. ShellExtension/SupportedExtensions.h holds the same list for
// the context menu's visibility gate; SupportedExtensionsSyncTests fails the build if they drift.
public static class SupportedExtensions
{
    public static readonly string[] All =
    [
        ".pdf",
    ];
}
