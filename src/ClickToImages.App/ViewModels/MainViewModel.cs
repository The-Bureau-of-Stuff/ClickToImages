using System.Collections.ObjectModel;
using ClickToImages.App.State;
using ClickToImages.Core.Export;
using ClickToImages.Core.Rendering;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ClickToImages.App.ViewModels;

// The page grid's state: which documents are open, which pages are checked for export, how each
// is rotated, and the undo history over all of that. Thumbnails are ThumbnailLoader's job. Holds no
// ResourceLoader, so the tests can construct it; MainWindow turns the counts into text.
public partial class MainViewModel : ObservableObject
{
    // Asked for a password-protected PDF's password, by file name; null when the user declines.
    private readonly Func<string, Task<string?>>? _askPassword;
    private readonly UndoStack<Action> _undoStack = new(capacity: 20);
    private readonly List<PageItem> _pages = [];

    // Bumped by every check or rotation change, undo included; compared with the version the last
    // export started from.
    private int _changeVersion;
    private int _exportedVersion;

    // Without askPassword, a password-protected PDF is skipped without asking.
    public MainViewModel(Func<string, Task<string?>>? askPassword = null)
    {
        _askPassword = askPassword;
    }

    public ObservableCollection<DocumentGroup> Documents { get; } = [];

    // PDFs left out of the grid on purpose, by encryption, as opposed to Documents' failed ones,
    // which are errors (spec §4.2). MainWindow lists them with the launch's skipped items.
    public List<SkippedDocument> SkippedDocuments { get; } = [];

    // Every page of every document, in grid order; PageItem.Index is the position in this list.
    public IReadOnlyList<PageItem> Pages => _pages;

    [ObservableProperty]
    private bool _showEmptyState = true;

    [ObservableProperty]
    private int _checkedPageCount;

    [ObservableProperty]
    private int _totalPageCount;

    // A selection the user has worked on and not exported since. Just opening PDFs and closing
    // again is not unsaved work, so nothing is until the first change; and with nothing checked
    // there is nothing to save either.
    public bool HasUnsavedChanges => CheckedPageCount > 0 && _changeVersion != _exportedVersion;

    public int ChangeVersion => _changeVersion;

    // version is the ChangeVersion the export started from, so edits made while it ran still count.
    public void MarkExported(int version) => _exportedVersion = version;

    /// <summary>
    /// One image per checked page, in grid order, named and placed by <paramref name="options"/>,
    /// which must have no naming problem. A page whose thumbnail failed would only fail again, so
    /// it is left out, and reported through <see cref="CheckedUnreadablePages"/>, rather than
    /// failing the whole export.
    /// </summary>
    public IReadOnlyList<PageExport> PlanExport(ExportOptions options) => _pages
        .Where(page => page.IsChecked && !page.HasError)
        .Select(page => new PageExport(
            page.Document.Renderer!, page.PageNumber, page.RotationDegrees,
            options.OutputPath(page.Document.Path, page.PageNumber, page.Document.PageCount)))
        .ToList();

    public IReadOnlyList<PageItem> CheckedUnreadablePages() =>
        _pages.Where(page => page.IsChecked && page.HasError).ToList();

    // Documents open one at a time in natural filename order, each joining the grid as soon as it
    // has opened, so the first one's thumbnails can start while later ones are still opening.
    // Appends to whatever is already loaded.
    public async Task LoadAsync(IEnumerable<string> pdfPaths)
    {
        ShowEmptyState = false;
        try
        {
            foreach (string path in pdfPaths.Order(NaturalSortComparer.Instance))
            {
                if (await OpenDocumentAsync(path) is not { } group)
                {
                    continue;
                }

                _pages.AddRange(group.Pages);
                Documents.Add(group);
                UpdatePageCounts();
            }
        }
        finally
        {
            ShowEmptyState = Documents.Count == 0;
        }
    }

    // Null when the PDF is skipped rather than shown. A password-protected one gets exactly one
    // prompt (spec §7): a refused or declined password skips it. The password is passed straight
    // to the renderer and dropped; it is never stored or logged (spec §10).
    private async Task<DocumentGroup?> OpenDocumentAsync(string path)
    {
        Exception failure;
        try
        {
            return await OpenAsync(path, password: null);
        }
        catch (Exception ex)
        {
            failure = ex;
        }

        switch (PdfOpenFailures.Classify(failure))
        {
            case PdfOpenProblem.UnsupportedEncryption:
                return Skip(path, SkipReason.UnsupportedEncryption);

            case PdfOpenProblem.PasswordRefused:
                string? password = _askPassword is null ? null : await _askPassword(Path.GetFileName(path));
                if (password is null)
                {
                    return Skip(path, SkipReason.NoPasswordGiven);
                }

                try
                {
                    return await OpenAsync(path, password);
                }
                catch (Exception ex) when (PdfOpenFailures.Classify(ex) == PdfOpenProblem.PasswordRefused)
                {
                    return Skip(path, SkipReason.WrongPassword);
                }
                catch (Exception ex)
                {
                    return DocumentGroup.Failed(Documents.Count, path, ex);
                }

            default:
                // A corrupt or unreadable PDF is that document's error, never the whole load's (spec §7).
                return DocumentGroup.Failed(Documents.Count, path, failure);
        }
    }

    private async Task<DocumentGroup> OpenAsync(string path, string? password)
    {
        // Off the UI thread: LoadFromFileAsync reads the whole cross-reference table first.
        PdfPageRenderer renderer = await Task.Run(() => PdfPageRenderer.OpenAsync(path, password));
        return DocumentGroup.Opened(Documents.Count, path, renderer, _pages.Count);
    }

    private DocumentGroup? Skip(string path, SkipReason reason)
    {
        SkippedDocuments.Add(new SkippedDocument(Path.GetFileName(path), reason));
        return null;
    }

    // The nearest page from fromIndex, stepping by step (±1), that the preview can show: a page
    // whose thumbnail failed would only fail again. Null past either end of the grid.
    public PageItem? FindPreviewablePage(int fromIndex, int step)
    {
        for (int index = fromIndex + step; index >= 0 && index < _pages.Count; index += step)
        {
            if (!_pages[index].HasError)
            {
                return _pages[index];
            }
        }

        return null;
    }

    public void CheckAllPages() => ApplyChecks(_pages, _ => true);

    public void CheckNoPages() => ApplyChecks(_pages, _ => false);

    public void InvertChecks() => ApplyChecks(_pages, page => !page.IsChecked);

    // Page numbers count within each document, so with several documents "odd" means odd pages of
    // each: the double-sided-scan case (spec §4.3).
    public void CheckOddPages() => ApplyChecks(_pages, page => page.PageNumber % 2 == 1);

    public void CheckEvenPages() => ApplyChecks(_pages, page => page.PageNumber % 2 == 0);

    public void SetPageChecked(PageItem page, bool isChecked) => ApplyChecks([page], _ => isChecked);

    /// <summary>
    /// Checks exactly the pages <paramref name="rangeText"/> names (<c>1-4, 7, 12-</c>), in every
    /// document, and unchecks the rest. It is validated against the longest document, so a page
    /// past the end of a shorter one simply isn't there. False, changing nothing, when the text
    /// isn't a valid range.
    /// </summary>
    public bool TryCheckRange(string rangeText)
    {
        if (_pages.Count == 0)
        {
            return false;
        }

        HashSet<int> pageNumbers;
        try
        {
            pageNumbers = [.. PageRange.Parse(rangeText, Documents.Max(document => document.PageCount))];
        }
        catch (FormatException)
        {
            return false;
        }

        ApplyChecks(_pages, page => pageNumbers.Contains(page.PageNumber));
        return true;
    }

    public void Rotate(IReadOnlyList<PageItem> pages, bool clockwise)
    {
        if (pages.Count == 0)
        {
            return;
        }

        Dictionary<PageItem, int> previous = pages.ToDictionary(page => page, page => page.RotationDegrees);
        foreach (PageItem page in pages)
        {
            if (clockwise)
            {
                page.RotateClockwise();
            }
            else
            {
                page.RotateCounterClockwise();
            }
        }

        _changeVersion++;
        _undoStack.Push(() =>
        {
            foreach ((PageItem page, int degrees) in previous)
            {
                page.RotationDegrees = degrees;
            }
        });
    }

    public void Undo()
    {
        if (_undoStack.TryPop(out Action? action))
        {
            _changeVersion++;
            action?.Invoke();
        }
    }

    // One undo step however many pages change, and none when nothing does, so a repeated "Select
    // all" doesn't bury real edits under empty steps. Every changed page flipped exactly once, so
    // flipping the same pages back is the undo.
    private void ApplyChecks(IEnumerable<PageItem> pages, Func<PageItem, bool> shouldBeChecked)
    {
        List<PageItem> changed = pages.Where(page => page.IsChecked != shouldBeChecked(page)).ToList();
        if (changed.Count == 0)
        {
            return;
        }

        FlipChecks(changed);
        _changeVersion++;
        _undoStack.Push(() => FlipChecks(changed));
    }

    private void FlipChecks(List<PageItem> pages)
    {
        foreach (PageItem page in pages)
        {
            page.IsChecked = !page.IsChecked;
        }

        UpdatePageCounts();
    }

    private void UpdatePageCounts()
    {
        TotalPageCount = _pages.Count;
        CheckedPageCount = _pages.Count(page => page.IsChecked);
    }
}
