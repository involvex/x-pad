using x_pad.Services;

namespace x_pad.Tests;

public class PdfExportServiceTests
{
    [Fact]
    public void ExportPlainText_writes_pdf_header_and_creates_file()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xpad-pdf-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "note.pdf");
        try
        {
            PdfExportService.ExportPlainText(path, "Notes", "hello\nworld");
            Assert.True(File.Exists(path));
            var bytes = File.ReadAllBytes(path);
            Assert.True(bytes.Length > 8);
            Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best-effort */ }
        }
    }

    [Fact]
    public void ExportPlainText_rejects_blank_path()
    {
        Assert.Throws<ArgumentException>(() => PdfExportService.ExportPlainText("", "t", "x"));
        Assert.Throws<ArgumentException>(() => PdfExportService.ExportPlainText("   ", "t", "x"));
    }

    [Fact]
    public void ExportPlainText_accepts_null_text_and_blank_title()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xpad-pdf-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "empty.pdf");
        try
        {
            PdfExportService.ExportPlainText(path, "  ", null!);
            Assert.True(File.Exists(path));
            Assert.True(new FileInfo(path).Length > 0);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best-effort */ }
        }
    }
}
