using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DocChat.Core;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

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
///   2. Words joined with spaces
///   3. Raw letters concatenated
/// and if PdfPig cannot open/parse the file at all, a last-resort scan
/// pulls literal strings out of the PDF content streams ((...) Tj / TJ).
/// Extracted text is validated: binary garbage (scanned or legacy-font
/// PDFs) is rejected instead of indexed. Only when no usable text
/// remains do we throw a clear
/// InvalidOperationException, which the API maps to HTTP 422.
/// </summary>
public class PdfTextExtractor : IDocumentTextExtractor
{
    public ExtractionResult Extract(Stream stream, string fileName)
    {
        // Buffer first: uploaded-file streams are not guaranteed seekable,
        // and PdfPig needs random access.
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        var bytes = buffer.ToArray();

        if (!fileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            return new ExtractionResult(
                new List<(int, string)> { (1, Encoding.UTF8.GetString(bytes)) }, 1);

        var (pages, pageCount) = ExtractWithPdfPig(bytes);

        // Drop pages whose "text" is binary garbage. This happens with
        // scanned PDFs and legacy non-Unicode fonts (e.g. old Devanagari
        // fonts): extraction returns compressed-stream bytes or gibberish
        // instead of real characters. Indexing that would poison answers.
        var usable = pages.Where(p => !string.IsNullOrWhiteSpace(p.Text) && !IsMostlyGarbage(p.Text)).ToList();

        if (usable.Count == 0)
        {
            var raw = ExtractRawContentStrings(bytes);
            if (!string.IsNullOrWhiteSpace(raw) && !IsMostlyGarbage(raw))
                usable = new List<(int, string)> { (1, raw) };
        }

        if (usable.Count == 0)
            throw new InvalidOperationException(
                $"No readable text could be extracted from this PDF ({pageCount} page(s)). " +
                "It is likely a scanned/image-only PDF or uses a legacy non-Unicode font, " +
                "so its text layer is not real characters. Please upload a Unicode text-based " +
                "PDF (selectable text) or a .txt file; scanned PDFs need OCR, which is not supported yet.");

        return new ExtractionResult(usable, Math.Max(pageCount, usable.Count));
    }

    /// <summary>
    /// True when text looks like binary garbage rather than language:
    /// a high share of control/replacement/private-use/symbol characters,
    /// or too few letters/digits/spaces. Real text in any script
    /// (Latin, Devanagari, ...) passes easily; compressed PDF stream
    /// bytes decoded as Latin-1 do not.
    /// </summary>
    internal static bool IsMostlyGarbage(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return true;
        var sample = text.Length > 4000 ? text[..4000] : text;
        int lettersDigitsSpace = 0, garbage = 0, total = 0;
        foreach (var ch in sample)
        {
            total++;
            if (char.IsLetterOrDigit(ch) || char.IsWhiteSpace(ch)) { lettersDigitsSpace++; continue; }
            var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (cat is UnicodeCategory.Control or UnicodeCategory.OtherNotAssigned
                or UnicodeCategory.PrivateUse or UnicodeCategory.Surrogate
                || ch == '\uFFFD')
                garbage++;
            else if (cat.ToString().StartsWith("Symbol") || cat == UnicodeCategory.OtherPunctuation)
                garbage++;
            // Ordinary punctuation (.,;:!?()-'"/) counts as neither.
        }
        if (total == 0) return true;
        return garbage > total * 0.10 || lettersDigitsSpace < total * 0.55;
    }

    private static (List<(int Page, string Text)> Pages, int PageCount) ExtractWithPdfPig(byte[] bytes)
    {
        var pages = new List<(int, string)>();
        // Page count from the Pages tree first, so it survives even if
        // PdfPig cannot open the file at all.
        var pageCount = CountFromPagesTree(bytes);
        try
        {
            using var pdf = PdfDocument.Open(bytes);
            // True page count from the document catalog, even if some
            // pages later fail extraction. PdfPig's NumberOfPages can
            // under-report on some files, so cross-check the /Count in
            // the Pages tree and take the largest believable value.
            pageCount = Math.Max(pdf.NumberOfPages, CountFromPagesTree(bytes));
            var seen = new HashSet<int>();
            foreach (var page in pdf.GetPages())
            {
                try { pages.Add((page.Number, ExtractPageText(page))); seen.Add(page.Number); }
                catch (Exception ex) { LogLayer("page", page.Number, ex); }
            }
            // Fill any pages enumeration missed.
            for (var i = 1; i <= pageCount; i++)
            {
                if (seen.Contains(i)) continue;
                try
                {
                    var page = pdf.GetPage(i);
                    pages.Add((page.Number, ExtractPageText(page)));
                }
                catch (Exception ex) { LogLayer("page", i, ex); }
            }
        }
        catch (Exception ex)
        {
            // Corrupt/encrypted/unusual PDFs: don't 500 the upload here —
            // the raw content-stream fallback in Extract() gets a chance.
            Console.Error.WriteLine($"PdfPig failed to parse PDF, will try raw fallback: {ex.GetType().Name}: {ex.Message}");
        }
        return (pages, Math.Max(pageCount, pages.Count));
    }

    private static int CountFromPagesTree(byte[] bytes)
    {
        var content = Encoding.Latin1.GetString(bytes);
        var best = 0;
        foreach (Match m in Regex.Matches(content, @"/Type\s*/Pages\b[^>]*?/Count\s+(\d+)", RegexOptions.Singleline))
            if (int.TryParse(m.Groups[1].Value, out var n)) best = Math.Max(best, n);
        return best;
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
