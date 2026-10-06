using System.Globalization;

namespace ClickToImages.Core.Rendering;

public static class PageFileNaming
{
    /// <summary>
    /// The default export folder: a subfolder beside the PDF, named after it. Exporting 120 pages
    /// loose into someone's Documents folder is hostile (spec §4.3).
    /// </summary>
    public static string DefaultOutputFolder(string pdfPath)
    {
        string fullPath = Path.GetFullPath(pdfPath);
        return Path.Combine(Path.GetDirectoryName(fullPath)!, Path.GetFileNameWithoutExtension(fullPath));
    }

    /// <summary>
    /// <c>report-p07.png</c>: the page number is zero-padded to the width of the page count, so
    /// the files sort in page order everywhere, not only in Explorer's natural sort.
    /// </summary>
    public static string DefaultFileName(string pdfPath, int pageNumber, int pageCount, PageImageFormat format)
    {
        int width = pageCount.ToString(CultureInfo.InvariantCulture).Length;
        string page = pageNumber.ToString(CultureInfo.InvariantCulture).PadLeft(width, '0');
        return $"{Path.GetFileNameWithoutExtension(pdfPath)}-p{page}{format.FileExtension()}";
    }
}
