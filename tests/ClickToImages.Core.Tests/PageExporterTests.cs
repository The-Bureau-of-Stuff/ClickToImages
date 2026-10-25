using ClickToImages.Core.Export;
using ClickToImages.Core.Rendering;

namespace ClickToImages.Core.Tests;

// Runs real renders into a temp folder. The fixture has 3 pages, so page 99 is a render that fails
// partway through an export.
public sealed class PageExporterTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("ClickToImagesExportTests").FullName;
    private readonly string pdfPath;

    public PageExporterTests()
    {
        pdfPath = Path.Combine(folder, "fixture.pdf");
        TestPdf.Write(pdfPath, (300, 200, 0), (300, 200, 0), (300, 200, 0));
    }

    public void Dispose()
    {
        Directory.Delete(folder, recursive: true);
    }

    [Fact]
    public async Task ExportAsync_WritesEveryPageToItsPath_AndNoTempFiles()
    {
        PdfPageRenderer renderer = await PdfPageRenderer.OpenAsync(pdfPath);
        string output = Path.Combine(folder, "out");
        var reported = new List<int>();

        await PageExporter.ExportAsync(
            [Page(renderer, 1, output, "a.png"), Page(renderer, 3, output, "b.png")],
            new PageRenderSettings { Dpi = 72 }, new SynchronousProgress(reported.Add), CancellationToken.None);

        Assert.Equal(["a.png", "b.png"], Directory.GetFiles(output).Select(Path.GetFileName).Order());
        Assert.Equal([1, 2], reported);
    }

    [Fact]
    public async Task ExportAsync_AppliesEachPagesOwnRotation()
    {
        PdfPageRenderer renderer = await PdfPageRenderer.OpenAsync(pdfPath);

        await PageExporter.ExportAsync(
            [new PageExport(renderer, 1, 90, Path.Combine(folder, "turned.png"))],
            new PageRenderSettings { Dpi = 72 }, null, CancellationToken.None);

        var decoder = await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(
            new MemoryStream(await File.ReadAllBytesAsync(Path.Combine(folder, "turned.png"))).AsRandomAccessStream());
        Assert.Equal((200u, 300u), (decoder.PixelWidth, decoder.PixelHeight));
    }

    [Fact]
    public async Task ExportAsync_CancelledAfterOnePage_LeavesNoFilesAndRemovesTheFolderItMade()
    {
        PdfPageRenderer renderer = await PdfPageRenderer.OpenAsync(pdfPath);
        string output = Path.Combine(folder, "out");
        using var cancellation = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => PageExporter.ExportAsync(
            [Page(renderer, 1, output, "a.png"), Page(renderer, 2, output, "b.png"), Page(renderer, 3, output, "c.png")],
            new PageRenderSettings { Dpi = 72 }, new SynchronousProgress(_ => cancellation.Cancel()), cancellation.Token));

        Assert.False(Directory.Exists(output));
    }

    [Fact]
    public async Task ExportAsync_FailingPartway_KeepsTheFileItWouldHaveReplaced()
    {
        PdfPageRenderer renderer = await PdfPageRenderer.OpenAsync(pdfPath);
        string existing = Path.Combine(folder, "a.png");
        File.WriteAllText(existing, "the user's own file");

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => PageExporter.ExportAsync(
            [Page(renderer, 1, folder, "a.png"), Page(renderer, 99, folder, "b.png")],
            new PageRenderSettings { Dpi = 72 }, null, CancellationToken.None));

        Assert.Equal("the user's own file", File.ReadAllText(existing));
        Assert.Equal(["a.png", "fixture.pdf"], Directory.GetFiles(folder).Select(Path.GetFileName).Order());
    }

    // Every page renders, then b.png can't be replaced because something holds it open. a.png has
    // already been replaced by then, and must get its old contents back.
    [Fact]
    public async Task ExportAsync_FailingWhileMovingIntoPlace_PutsBackEveryFileItReplaced()
    {
        PdfPageRenderer renderer = await PdfPageRenderer.OpenAsync(pdfPath);
        File.WriteAllText(Path.Combine(folder, "a.png"), "old a");
        File.WriteAllText(Path.Combine(folder, "b.png"), "old b");

        using (new FileStream(Path.Combine(folder, "b.png"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            await Assert.ThrowsAsync<IOException>(() => PageExporter.ExportAsync(
                [Page(renderer, 1, folder, "a.png"), Page(renderer, 2, folder, "b.png")],
                new PageRenderSettings { Dpi = 72 }, null, CancellationToken.None));
        }

        Assert.Equal(("old a", "old b"),
            (File.ReadAllText(Path.Combine(folder, "a.png")), File.ReadAllText(Path.Combine(folder, "b.png"))));
        Assert.Equal(["a.png", "b.png", "fixture.pdf"], Directory.GetFiles(folder).Select(Path.GetFileName).Order());
    }

    [Fact]
    public async Task ExportAsync_Completed_ReplacesAnExistingFile()
    {
        PdfPageRenderer renderer = await PdfPageRenderer.OpenAsync(pdfPath);
        string existing = Path.Combine(folder, "a.png");
        File.WriteAllText(existing, "old");

        await PageExporter.ExportAsync(
            [Page(renderer, 1, folder, "a.png")], new PageRenderSettings { Dpi = 72 }, null, CancellationToken.None);

        Assert.NotEqual("old", File.ReadAllText(existing));
    }

    [Fact]
    public async Task ExportAsync_TwoPagesToOnePath_ThrowsBeforeWritingAnything()
    {
        PdfPageRenderer renderer = await PdfPageRenderer.OpenAsync(pdfPath);
        string output = Path.Combine(folder, "out");

        await Assert.ThrowsAsync<ArgumentException>(() => PageExporter.ExportAsync(
            [Page(renderer, 1, output, "same.png"), Page(renderer, 2, output, "SAME.png")],
            new PageRenderSettings(), null, CancellationToken.None));

        Assert.False(Directory.Exists(output));
    }

    [Fact]
    public void FirstDuplicatePath_IgnoresCase_AndNullWhenAllDiffer()
    {
        Assert.Equal(@"C:\out\a.png", PageExporter.FirstDuplicatePath([@"C:\out\a.png", @"C:\out\b.png", @"C:\OUT\A.PNG"]),
            StringComparer.OrdinalIgnoreCase);
        Assert.Null(PageExporter.FirstDuplicatePath([@"C:\out\a.png", @"C:\out\b.png"]));
    }

    private static PageExport Page(PdfPageRenderer renderer, int pageNumber, string folder, string name) =>
        new(renderer, pageNumber, 0, Path.Combine(folder, name));

    // Progress<T> posts to the thread pool, so a cancel from it would land at no particular page.
    private sealed class SynchronousProgress(Action<int> report) : IProgress<int>
    {
        public void Report(int value) => report(value);
    }
}
