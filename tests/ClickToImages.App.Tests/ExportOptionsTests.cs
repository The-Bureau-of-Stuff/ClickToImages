using ClickToImages.App.State;
using ClickToImages.Core.Export;
using ClickToImages.Core.Rendering;

namespace ClickToImages.App.Tests;

public class ExportOptionsTests
{
    [Fact]
    public void Defaults_AreGoodPngIntoASubfolderNamedAfterThePdf()
    {
        var options = new ExportOptions();

        Assert.Equal(150, options.RenderSettings.Dpi);
        Assert.Equal(@"C:\docs\report\report-p07.png", options.OutputPath(@"C:\docs\report.pdf", 7, 12));
    }

    [Theory]
    [InlineData(PageImageFormat.Png, true)]
    [InlineData(PageImageFormat.Jpeg, false)]
    [InlineData(PageImageFormat.Tiff, false)]
    public void RenderSettings_ApplyTransparencyToPngOnly(PageImageFormat format, bool expected)
    {
        var options = new ExportOptions { Format = format, TransparentBackground = true };

        Assert.Equal(expected, options.RenderSettings.TransparentBackground);
    }

    [Fact]
    public void OutputPath_UsesThePatternPresetDpiAndFormat()
    {
        var options = new ExportOptions
        {
            Resolution = ResolutionPreset.Print,
            Format = PageImageFormat.Jpeg,
            OutputLocation = OutputLocation.BesidePdf,
            NamingPattern = "{name} {page}of{total} {dpi}",
        };

        Assert.Equal(@"C:\docs\report 3of9 300.jpg", options.OutputPath(@"C:\docs\report.pdf", 3, 9));
    }
}
