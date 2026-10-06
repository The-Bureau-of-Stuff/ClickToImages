using ClickToImages.Core.Rendering;

namespace ClickToImages.Core.Tests;

public class PageFileNamingTests
{
    [Theory]
    [InlineData(7, 9, PageImageFormat.Png, "report-p7.png")]
    [InlineData(7, 12, PageImageFormat.Jpeg, "report-p07.jpg")]
    [InlineData(7, 200, PageImageFormat.Tiff, "report-p007.tif")]
    [InlineData(200, 200, PageImageFormat.Png, "report-p200.png")]
    public void DefaultFileName_PadsPageToWidthOfPageCount(
        int pageNumber, int pageCount, PageImageFormat format, string expected)
    {
        Assert.Equal(expected, PageFileNaming.DefaultFileName(@"C:\docs\report.pdf", pageNumber, pageCount, format));
    }

    [Fact]
    public void DefaultFileName_KeepsDotsInsideTheName()
    {
        Assert.Equal("v1.2 notes-p1.png", PageFileNaming.DefaultFileName(@"C:\docs\v1.2 notes.pdf", 1, 1, PageImageFormat.Png));
    }

    [Fact]
    public void DefaultOutputFolder_IsSubfolderNamedAfterPdfBesideIt()
    {
        Assert.Equal(@"C:\docs\scans\report", PageFileNaming.DefaultOutputFolder(@"C:\docs\scans\report.pdf"));
    }
}
