using DocChat.Core;
using UglyToad.PdfPig;

namespace DocChat.Infrastructure;

/// <summary>Extracts text per page from PDFs (PdfPig) and plain-text files.</summary>
public class PdfTextExtractor : IDocumentTextExtractor
{
    public IReadOnlyList<(int Page, string Text)> Extract(Stream stream, string fileName)
    {
        if (fileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            using var pdf = PdfDocument.Open(stream);
            return pdf.GetPages().Select(p => (p.Number, p.Text)).ToList();
        }
        using var reader = new StreamReader(stream);
        return new List<(int, string)> { (1, reader.ReadToEnd()) };
    }
}
