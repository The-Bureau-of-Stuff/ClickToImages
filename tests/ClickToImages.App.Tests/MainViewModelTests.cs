using ClickToImages.App.State;
using ClickToImages.App.ViewModels;
using ClickToImages.Core.Export;
using ClickToImages.Core.Tests;

namespace ClickToImages.App.Tests;

// Runs over real generated PDFs: "long.pdf" has 3 pages and "short.pdf" 2, so selections that
// count pages across the whole grid instead of within each document come out visibly wrong.
public sealed class MainViewModelTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("ClickToImagesAppTests").FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task LoadAsync_OpensDocumentsInNaturalOrder_WithGridIndexesRunningAcrossThem()
    {
        var viewModel = new MainViewModel();

        await viewModel.LoadAsync([WritePdf("scan10.pdf", 2), WritePdf("scan2.pdf", 3)]);

        Assert.Equal(["scan2.pdf", "scan10.pdf"], viewModel.Documents.Select(document => document.FileName));
        Assert.Equal([0, 1, 2, 3, 4], viewModel.Pages.Select(page => page.Index));
        Assert.Equal(["scan2.pdf", "scan2.pdf", "scan2.pdf", "scan10.pdf", "scan10.pdf"],
            viewModel.Pages.Select(page => page.Document.FileName));
        Assert.Equal((5, 5), (viewModel.CheckedPageCount, viewModel.TotalPageCount));
    }

    [Fact]
    public async Task LoadAsync_CorruptPdf_BecomesAnErrorGroupWithoutStoppingTheOthers()
    {
        string corrupt = Path.Combine(_folder, "broken.pdf");
        File.WriteAllText(corrupt, "not a PDF at all");
        var viewModel = new MainViewModel();

        await viewModel.LoadAsync([corrupt, WritePdf("good.pdf", 2)]);

        DocumentGroup broken = viewModel.Documents.Single(document => document.FileName == "broken.pdf");
        Assert.True(broken.HasFailed);
        Assert.Empty(broken.Pages);
        Assert.Equal(2, viewModel.TotalPageCount);
        Assert.False(viewModel.ShowEmptyState);
    }

    [Fact]
    public async Task CheckOddPages_CountsPagesWithinEachDocument()
    {
        MainViewModel viewModel = await LoadLongAndShortAsync();

        viewModel.CheckOddPages();

        Assert.Equal(["long.pdf p1", "long.pdf p3", "short.pdf p1"], CheckedPages(viewModel));
        Assert.Equal(3, viewModel.CheckedPageCount);
    }

    [Fact]
    public async Task CheckEvenPages_CountsPagesWithinEachDocument()
    {
        MainViewModel viewModel = await LoadLongAndShortAsync();

        viewModel.CheckEvenPages();

        Assert.Equal(["long.pdf p2", "short.pdf p2"], CheckedPages(viewModel));
    }

    [Fact]
    public async Task InvertChecks_SwapsCheckedAndUnchecked()
    {
        MainViewModel viewModel = await LoadLongAndShortAsync();
        viewModel.SetPageChecked(viewModel.Pages[1], false);

        viewModel.InvertChecks();

        Assert.Equal(["long.pdf p2"], CheckedPages(viewModel));
    }

    [Fact]
    public async Task TryCheckRange_AppliesToEveryDocument_AndAllowsPagesOnlyTheLongerOneHas()
    {
        MainViewModel viewModel = await LoadLongAndShortAsync();

        Assert.True(viewModel.TryCheckRange("1, 3"));

        Assert.Equal(["long.pdf p1", "long.pdf p3", "short.pdf p1"], CheckedPages(viewModel));
    }

    [Theory]
    [InlineData("4")]
    [InlineData("2-1")]
    [InlineData("first page")]
    public async Task TryCheckRange_InvalidRange_ReturnsFalseAndChangesNothing(string rangeText)
    {
        MainViewModel viewModel = await LoadLongAndShortAsync();
        viewModel.CheckOddPages();

        Assert.False(viewModel.TryCheckRange(rangeText));

        Assert.Equal(["long.pdf p1", "long.pdf p3", "short.pdf p1"], CheckedPages(viewModel));
    }

    [Fact]
    public async Task Undo_RevertsABulkSelectionInOneStep()
    {
        MainViewModel viewModel = await LoadLongAndShortAsync();
        viewModel.SetPageChecked(viewModel.Pages[0], false);
        viewModel.CheckNoPages();

        viewModel.Undo();

        Assert.Equal(["long.pdf p2", "long.pdf p3", "short.pdf p1", "short.pdf p2"], CheckedPages(viewModel));
        Assert.Equal(4, viewModel.CheckedPageCount);
    }

    [Fact]
    public async Task Selection_ThatChangesNothing_AddsNoUndoStep()
    {
        MainViewModel viewModel = await LoadLongAndShortAsync();
        viewModel.SetPageChecked(viewModel.Pages[0], false);
        viewModel.CheckNoPages();
        viewModel.CheckNoPages();

        viewModel.Undo();

        Assert.Equal(4, viewModel.CheckedPageCount);
    }

    [Fact]
    public async Task Undo_RestoresEachRotatedPage()
    {
        MainViewModel viewModel = await LoadLongAndShortAsync();
        viewModel.Rotate([viewModel.Pages[0]], clockwise: true);
        viewModel.Rotate([viewModel.Pages[0], viewModel.Pages[4]], clockwise: false);

        Assert.Equal((0, 270), (viewModel.Pages[0].RotationDegrees, viewModel.Pages[4].RotationDegrees));

        viewModel.Undo();

        Assert.Equal((90, 0), (viewModel.Pages[0].RotationDegrees, viewModel.Pages[4].RotationDegrees));
    }

    [Theory]
    [InlineData(1, 1, 3)]
    [InlineData(3, -1, 1)]
    public async Task FindPreviewablePage_StepsPastAPageThatFailedToRender(int fromIndex, int step, int expectedIndex)
    {
        MainViewModel viewModel = await LoadLongAndShortAsync();
        viewModel.Pages[2].HasError = true;

        Assert.Equal(expectedIndex, viewModel.FindPreviewablePage(fromIndex, step)?.Index);
    }

    [Theory]
    [InlineData(0, -1)]
    [InlineData(4, 1)]
    public async Task FindPreviewablePage_PastEitherEnd_IsNull(int fromIndex, int step)
    {
        MainViewModel viewModel = await LoadLongAndShortAsync();

        Assert.Null(viewModel.FindPreviewablePage(fromIndex, step));
    }

    [Fact]
    public async Task PlanExport_NamesEachCheckedPageFromItsOwnDocument_WithItsRotation()
    {
        MainViewModel viewModel = await LoadLongAndShortAsync();
        viewModel.SetPageChecked(viewModel.Pages[1], false);
        viewModel.Rotate([viewModel.Pages[3]], clockwise: true);

        IReadOnlyList<PageExport> plan = viewModel.PlanExport(new ExportOptions());

        Assert.Equal(
            [@"long\long-p1.png", @"long\long-p3.png", @"short\short-p1.png", @"short\short-p2.png"],
            plan.Select(export => Path.GetRelativePath(_folder, export.OutputPath)));
        Assert.Equal([0, 0, 90, 0], plan.Select(export => export.RotationDegrees));
        Assert.Equal([1, 3, 1, 2], plan.Select(export => export.PageNumber));
    }

    [Fact]
    public async Task PlanExport_LeavesOutACheckedPageThatFailedToRender_AndReportsIt()
    {
        MainViewModel viewModel = await LoadLongAndShortAsync();
        viewModel.Pages[2].HasError = true;

        IReadOnlyList<PageExport> plan = viewModel.PlanExport(new ExportOptions());

        Assert.DoesNotContain(plan, export => export.OutputPath.EndsWith("long-p3.png", StringComparison.Ordinal));
        Assert.Equal([viewModel.Pages[2]], viewModel.CheckedUnreadablePages());
    }

    // Two report.pdf files from different folders, exported into one chosen folder.
    [Fact]
    public async Task PlanExport_SameNamedPdfsIntoOneFolder_CollideOnTheDefaultPattern()
    {
        string first = Path.Combine(Directory.CreateDirectory(Path.Combine(_folder, "a")).FullName, "report.pdf");
        string second = Path.Combine(Directory.CreateDirectory(Path.Combine(_folder, "b")).FullName, "report.pdf");
        TestPdf.Write(first, (200, 300, 0));
        TestPdf.Write(second, (200, 300, 0));
        var viewModel = new MainViewModel();
        await viewModel.LoadAsync([first, second]);
        var options = new ExportOptions { OutputLocation = OutputLocation.ChosenFolder, ChosenFolder = _folder };

        string? duplicate = PageExporter.FirstDuplicatePath(viewModel.PlanExport(options).Select(export => export.OutputPath));

        Assert.Equal(Path.Combine(_folder, "report-p1.png"), duplicate);
    }

    [Fact]
    public async Task HasUnsavedChanges_OnlyOnceSomethingChanges_AndUntilAnExportFromThatState()
    {
        MainViewModel viewModel = await LoadLongAndShortAsync();
        Assert.False(viewModel.HasUnsavedChanges);

        viewModel.Rotate([viewModel.Pages[0]], clockwise: true);
        Assert.True(viewModel.HasUnsavedChanges);

        viewModel.MarkExported(viewModel.ChangeVersion);
        Assert.False(viewModel.HasUnsavedChanges);

        viewModel.Undo();
        Assert.True(viewModel.HasUnsavedChanges);
    }

    [Fact]
    public async Task HasUnsavedChanges_ChangeDuringTheExport_StillCounts()
    {
        MainViewModel viewModel = await LoadLongAndShortAsync();
        viewModel.CheckOddPages();
        int exportStartedFrom = viewModel.ChangeVersion;
        viewModel.Rotate([viewModel.Pages[0]], clockwise: true);

        viewModel.MarkExported(exportStartedFrom);

        Assert.True(viewModel.HasUnsavedChanges);
    }

    [Fact]
    public async Task HasUnsavedChanges_NothingChecked_IsFalse()
    {
        MainViewModel viewModel = await LoadLongAndShortAsync();

        viewModel.CheckNoPages();

        Assert.False(viewModel.HasUnsavedChanges);
    }

    private async Task<MainViewModel> LoadLongAndShortAsync()
    {
        var viewModel = new MainViewModel();
        await viewModel.LoadAsync([WritePdf("long.pdf", 3), WritePdf("short.pdf", 2)]);
        return viewModel;
    }

    private string WritePdf(string name, int pageCount)
    {
        string path = Path.Combine(_folder, name);
        TestPdf.Write(path, Enumerable.Repeat((200, 300, 0), pageCount).ToArray());
        return path;
    }

    private static List<string> CheckedPages(MainViewModel viewModel) =>
        viewModel.Pages
            .Where(page => page.IsChecked)
            .Select(page => $"{page.Document.FileName} p{page.PageNumber}")
            .ToList();
}
