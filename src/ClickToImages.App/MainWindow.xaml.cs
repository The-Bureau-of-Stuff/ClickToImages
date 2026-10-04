using Bureau.Common;
using ClickToImages.App.Diagnostics;
using ClickToImages.App.State;
using Microsoft.UI.Xaml;
using Microsoft.Windows.ApplicationModel.Resources;

namespace ClickToImages.App;

public sealed partial class MainWindow : Window
{
    private static readonly ResourceLoader ResourceLoader = new();

    private bool _optionsExpanded;

    // pdfPaths come from the shell extension's .list file or the dev command line; skippedNames
    // are items the selection included but the shell extension excluded. The PDFs only set the
    // window title for now — loading them into the page grid is M2 (spec §6).
    public MainWindow(IReadOnlyList<string> pdfPaths, IReadOnlyList<string> skippedNames)
    {
        InitializeComponent();

        string? sourceFolder = pdfPaths.Count > 0 ? Path.GetDirectoryName(pdfPaths[0]) : null;
        Title = WindowTitle.Format(
            sourceFolder,
            ResourceLoader.GetString("WindowTitle"),
            ResourceLoader.GetString("WindowTitleWithFolderFormat"));

        AboutDialog.ProductName = ResourceLoader.GetString("WindowTitle");
        AboutDialog.Description = ResourceLoader.GetString("AppDescriptionText");
        AboutDialog.LogDirectoryPath = AppLog.LogDirectoryPath;

        IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);

        // Package.appxmanifest's Square44x44Logo only covers the Start tile/pinned-shortcut
        // icon and (when packaged) the taskbar — the running window's own titlebar icon needs
        // this explicit call regardless of packaging state, or it falls back to WinUI's
        // generic default icon.
        Microsoft.UI.WindowId windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
        Microsoft.UI.Windowing.AppWindow.GetFromWindowId(windowId).SetIcon("Assets\\ClickToImages.ico");

        TitleBarTheme.Follow(this, RootGrid);

        if (skippedNames.Count > 0)
        {
            SkippedFilesInfoBar.Message = string.Format(
                ResourceLoader.GetString("SkippedFilesFormat"), skippedNames.Count, string.Join(", ", skippedNames));
            SkippedFilesInfoBar.IsOpen = true;
        }
    }

    public void ShowErrorMessage(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private async void AboutButton_Click(object sender, RoutedEventArgs e)
    {
        AboutDialog.XamlRoot = RootGrid.XamlRoot;
        await AboutDialog.ShowAsync();
    }

    private void OptionsHeaderButton_Click(object sender, RoutedEventArgs e)
    {
        _optionsExpanded = !_optionsExpanded;
        OptionsBody.Visibility = _optionsExpanded ? Visibility.Visible : Visibility.Collapsed;
        OptionsHeaderChevron.Glyph = _optionsExpanded ? "" : "";
    }
}
