using System.Globalization;
using System.Text;

namespace ClickToImages.Core.Tests;

// Writes a minimal valid PDF so the render tests run against the real Windows.Data.Pdf without a
// binary fixture in the repo. Each page is a MediaBox in points and an optional /Rotate. By default
// every page draws a black 50pt square at its bottom-left corner (so the top-right corner is always
// background); WriteCheckerboard fills the page with 2pt squares, detail that JPEG can't flatten.
internal static class TestPdf
{
    public static void Write(string path, params (int WidthPt, int HeightPt, int Rotate)[] pages)
    {
        WritePages(path, "0 0 0 rg 0 0 50 50 re f", pages);
    }

    public static void WriteCheckerboard(string path, int widthPt, int heightPt)
    {
        var squares = new StringBuilder("0 0 0 rg");
        for (int y = 0; y < heightPt; y += 2)
        {
            for (int x = (y / 2) % 2 * 2; x < widthPt; x += 4)
            {
                squares.Append(CultureInfo.InvariantCulture, $" {x} {y} 2 2 re");
            }
        }

        WritePages(path, squares.Append(" f").ToString(), [(widthPt, heightPt, 0)]);
    }

    private static void WritePages(string path, string content, (int WidthPt, int HeightPt, int Rotate)[] pages)
    {
        var objects = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            $"<< /Type /Pages /Count {pages.Length} /Kids [{string.Join(" ", pages.Select((_, i) => $"{3 + (i * 2)} 0 R"))}] >>",
        };
        for (int i = 0; i < pages.Length; i++)
        {
            (int width, int height, int rotate) = pages[i];
            objects.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {width} {height}] /Rotate {rotate} /Contents {4 + (i * 2)} 0 R >>");
            objects.Add($"<< /Length {content.Length} >>\nstream\n{content}\nendstream");
        }

        var pdf = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (int i = 0; i < objects.Count; i++)
        {
            offsets.Add(pdf.Length);
            pdf.Append(CultureInfo.InvariantCulture, $"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }

        int xrefOffset = pdf.Length;
        pdf.Append(CultureInfo.InvariantCulture, $"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (int offset in offsets)
        {
            pdf.Append(CultureInfo.InvariantCulture, $"{offset:D10} 00000 n \n");
        }

        pdf.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF\n");
        File.WriteAllText(path, pdf.ToString(), Encoding.ASCII);
    }
}
