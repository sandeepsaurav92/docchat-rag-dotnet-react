using System.Text;
using System.Text.RegularExpressions;
using DocChat.Core;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace DocChat.Infrastructure;

/// <summary>
/// Extracts text per page from PDFs (PdfPig) and plain-text files.
///
/// Robustness notes (learned from a live HTTP 500 on a minimal hand-built
/// PDF): some PDFs — e.g. ones using a standard Type1 font with no
/// /Encoding entry — make PdfPig's Page.Text throw instead of returning
/// text. One bad page must never fail the whole upload, so extraction is
/// layered per page:
///   1. Page.Text
///   2. ContentOrderTextExtractor
///   3. Words joined with spaces
///   4. Raw letters concatenated
/// and if PdfPig cannot open/parse the file at all, a last-resort scan
/// pulls literal strings out of the PDF content streams ((...) Tj / TJ).
/// Only when every layer yields nothing do we throw a clear
/// InvalidOperationException, which the API maps to HTTP 422.
/// </summary>
public class PdfTextExtractor : IDocumentTextExtractor
{
    public IReadOnlyList<(int Page, string Text)> Extract(Stream stream, string fileName)
    {
        // Buffer first: uploaded-file streams are not guaranteed seekable,
        // and PdfPig needs random access.
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        var bytes = buffer.ToArray();

        if (!fileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            return new List<(int, string)> { (1, Encoding.UTF8.GetString(bytes)) };

        var pages = ExtractWithPdfPig(bytes);
        if (pages.All(p => string.IsNullOrWhiteSpace(p.Text)))
        {
            var raw = ExtractRawContentStrings(bytes);
            if (!string.IsNullOrWhiteSpace(raw))
                pages = new List<(int, string)> { (1, raw) };
        }

        if (pages.All(p => string.IsNullOrWhiteSpace(p.Text)))
            throw new InvalidOperationException(
                "No extractable text found in this PDF. It may be a scanned/image-only PDF, " +
                "which needs OCR (not supported yet). Please upload a text-based PDF or a .txt file.");

        return pages;
    }

    private static List<(int Page, string Text)> ExtractWithPdfPig(byte[] bytes)
    {
        var pages = new List<(int, string)>();
        try
        {
            using var pdf = PdfDocument.Open(bytes);
            foreach (var page in pdf.GetPages())
                pages.Add((page.Number, ExtractPageText(page)));
        }
        catch (Exception ex)
        {
            // Corrupt/encrypted/unusual PDFs: don't 500 the upload here —
            // the raw content-stream fallback in Extract() gets a chance.
            Console.Error.WriteLine($"PdfPig failed to parse PDF, will try raw fallback: {ex.GetType().Name}: {ex.Message}");
        }
        return pages;
    }

    private static string ExtractPageText(Page page)
    {
        // Each layer is isolated: a throw in one must not lose the page.
        try
        {
            var text = page.Text;
            if (!string.IsNullOrWhiteSpace(text)) return text;
        }
        catch (Exception ex) { LogLayer("Page.Text", page.Number, ex); }

        try
        {
            var text = ContentOrderTextExtractor.GetText(page);
            if (!string.IsNullOrWhiteSpace(text)) return text;
        }
        catch (Exception ex) { LogLayer("ContentOrderTextExtractor", page.Number, ex); }

        try
        {
            var text = string.Join(' ', page.GetWords().Select(w => w.Text));
            if (!string.IsNullOrWhiteSpace(text)) return text;
        }
        catch (Exception ex) { LogLayer("GetWords", page.Number, ex); }

        try
        {
            var text = string.Concat(page.Letters.Select(l => l.Value));
            if (!string.IsNullOrWhiteSpace(text)) return text;
        }
        catch (Exception ex) { LogLayer("Letters", page.Number, ex); }

        return string.Empty;
    }

    private static void LogLayer(string layer, int page, Exception ex) =>
        Console.Error.WriteLine($"PDF text extraction layer {layer} failed on page {page}: {ex.GetType().Name}: {ex.Message}");

    /// <summary>
    /// Last resort for PDFs PdfPig cannot handle: pull literal strings
    /// shown by Tj/TJ operators out of (uncompressed) content streams.
    /// </summary>
    private static string ExtractRawContentStrings(byte[] bytes)
    {
        var content = Encoding.Latin1.GetString(bytes);
        var parts = new List<string>();
        foreach (Match m in Regex.Matches(content, @"\((?:\\.|[^()\\])*\)\s*(?:Tj|TJ|'|"")"))
            parts.Add(UnescapePdfString(m.Value[1..m.Value.LastIndexOf(')')]));
        foreach (Match m in Regex.Matches(content, @"\[((?:\((?:\\.|[^()\\])*\)|[^\]])*)\]\s*TJ"))
            foreach (Match s in Regex.Matches(m.Groups[1].Value, @"\((?:\\.|[^()\\])*\)"))
                parts.Add(UnescapePdfString(s.Value[1..^1]));
        return string.Join(' ', parts.Where(p => !string.IsNullOrWhiteSpace(p)));
    }

    private static string UnescapePdfString(string s) => s
        .Replace("\\(", "(").Replace("\\)", ")").Replace("\\\\", "\\")
        .Replace("\\n", " ").Replace("\\r", " ").Replace("\\t", " ");
}
