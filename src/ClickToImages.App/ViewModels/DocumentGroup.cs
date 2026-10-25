using ClickToImages.Core.Rendering;

namespace ClickToImages.App.ViewModels;

// One source PDF and its pages, shown under its own header in the grid (spec §4.3). A PDF that
// failed to open keeps its header, with the reason and no pages, so it isn't silently missing.
public sealed class DocumentGroup
{
    private DocumentGroup(int index, string path, PdfPageRenderer? renderer, Exception? openFailure)
    {
        Index = index;
        Path = path;
        FileName = System.IO.Path.GetFileName(path);
        Renderer = renderer;
        OpenFailure = openFailure;
    }

    // Position among the loaded documents; ThumbnailQueue's per-document key.
    public int Index { get; }

    public string Path { get; }

    public string FileName { get; }

    // Null only when the PDF failed to open, in which case Pages is empty.
    public PdfPageRenderer? Renderer { get; }

    public bool HasFailed => Renderer is null;

    // Kept whole for MainWindow to log; the view model has no log of its own, so its tests don't
    // write to the real log folder.
    public Exception? OpenFailure { get; }

    // The system's reason, when it gives one: a corrupt PDF fails with an empty message.
    public string? ErrorMessage => OpenFailure?.Message;

    public IReadOnlyList<PageItem> Pages { get; private set; } = [];

    public int PageCount => Pages.Count;

    // firstPageIndex is where this document's first page sits in the whole grid.
    public static DocumentGroup Opened(int index, string path, PdfPageRenderer renderer, int firstPageIndex)
    {
        var group = new DocumentGroup(index, path, renderer, null);
        group.Pages = Enumerable.Range(1, renderer.PageCount)
            .Select(pageNumber => new PageItem(group, pageNumber, firstPageIndex + pageNumber - 1))
            .ToList();
        return group;
    }

    public static DocumentGroup Failed(int index, string path, Exception openFailure) =>
        new(index, path, null, openFailure);
}
