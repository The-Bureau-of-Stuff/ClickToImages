namespace ClickToImages.Core.Rendering;

public sealed record PageRenderSettings
{
    // 96 is the API's own default and renders text like a fax (spec §4.2); never fall back to it.
    public const int DefaultDpi = 150;

    private readonly int dpi = DefaultDpi;
    private readonly int jpegQuality = 90;

    public int Dpi
    {
        get => dpi;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value, nameof(Dpi));
            dpi = value;
        }
    }

    public PageImageFormat Format { get; init; } = PageImageFormat.Png;

    public bool TransparentBackground { get; init; }

    // 1-100; ignored for PNG and TIFF. 90 is what WIC's JPEG encoder uses when not told.
    public int JpegQuality
    {
        get => jpegQuality;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1, nameof(JpegQuality));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 100, nameof(JpegQuality));
            jpegQuality = value;
        }
    }
}
