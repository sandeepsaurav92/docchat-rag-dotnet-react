using System.Text;
using DocChat.Core;
using DocChat.Infrastructure;
using Xunit;

namespace DocChat.UnitTests;

public class RagTests
{
    [Fact]
    public void Chunker_ProducesOverlappingChunks()
    {
        var text = string.Join(' ', Enumerable.Repeat("retrieval augmented generation", 200));
        var chunks = TextChunker.Chunk(text, chunkSize: 300, overlap: 60);
        Assert.True(chunks.Count > 3);
        Assert.All(chunks, c => Assert.True(c.Length <= 300));
    }

    [Fact]
    public async Task LocalEmbeddings_SimilarTextScoresHigher()
    {
        var embeddings = new LocalHashEmbeddingService();
        var a = await embeddings.EmbedAsync("annual leave policy carry forward days");
        var b = await embeddings.EmbedAsync("leave policy allows carry forward of days");
        var c = await embeddings.EmbedAsync("quarterly revenue growth and profit margin");
        Assert.True(TextChunker.CosineSimilarity(a, b) > TextChunker.CosineSimilarity(a, c));
    }

    [Fact]
    public async Task RagPipeline_IngestThenAsk_ReturnsCitation()
    {
        var store = new InMemoryVectorStore();
        var rag = new RagService(
            new PdfTextExtractor(),
            new LocalHashEmbeddingService(),
            store,
            new SemanticKernelAnswerService(null, null, null));

        var text = "Employees are entitled to 24 days of annual leave. " +
                   "A maximum of 10 unused leave days may be carried forward to the next year.";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var doc = await rag.IngestAsync(stream, "handbook.txt", text.Length);
        Assert.True(doc.Chunks >= 1);

        var answer = await rag.AskAsync("How many annual leave days can I carry forward?");
        Assert.NotEmpty(answer.Citations);
        Assert.Equal("handbook.txt", answer.Citations[0].DocumentName);
        Assert.Contains("leave", answer.Answer, StringComparison.OrdinalIgnoreCase);
    }

    // Regression test for the live HTTP 500 on PDF upload: this is a real
    // minimal PDF (standard Type1 Helvetica, no /Encoding) of the kind
    // that made PdfPig's Page.Text throw. Upload must succeed end to end.
    private const string MinimalPdfBase64 =
        "JVBERi0xLjQKMSAwIG9iago8PCAvVHlwZSAvQ2F0YWxvZyAvUGFnZXMgMiAwIFIgPj4KZW5kb2JqCjIgMCBvYmoKPDwgL1R5cGUgL1BhZ2VzIC9LaWRzIFszIDAgUl0gL0NvdW50IDEgPj4KZW5kb2JqCjMgMCBvYmoKPDwgL1R5cGUgL1BhZ2UgL1BhcmVudCAyIDAgUiAvTWVkaWFCb3ggWzAgMCA2MTIgODQyXSAvQ29udGVudHMgNCAwIFIgL1Jlc291cmNlcyA8PCAvRm9udCA8PCAvRjEgNSAwIFIgPj4gPj4KZW5kb2JqCjQgMCBvYmoKPDwgL0xlbmd0aCAyNzkgPj4Kc3RyZWFtCkJUIC9GMSAxNCBUZiA1MCA4MDAgVGQgKFNhbmRlZXAgVGVzdCBEb2N1bWVudCkgVGogMCAtMjQgVGQgIChQcm9qZWN0IERvY0NoYXQgaXMgYSBSQUcgc3lzdGVtIGJ1aWx0IHdpdGggQVNQLk5FVCBDb3JlIGFuZCBSZWFjdC4pIFRqIDAgLTI0IFRkICAoVGhlIHNlY3JldCBjb2RlIHdvcmQgaW4gdGhpcyBkb2N1bWVudCBpcyBNYW5nb1RpZ2VyNDIuKSBUaiAwIC0yNCBUZCAgKEFubnVhbCBsZWF2ZSBpcyAyNCBkYXlzIGFuZCBzaWNrIGxlYXZlIGlzIDEyIGRheXMuKSBUaiAwIC0yNCBUZCBFVAplbmRzdHJlYW0KZW5kb2JqCjUgMCBvYmoKPDwgL1R5cGUgL0ZvbnQgL1N1YnR5cGUgL1R5cGUxIC9CYXNlRm9udCAvSGVsdmV0aWNhID4+CmVuZG9iagp4cmVmCjAgNgowMDAwMDAwMDAwIDY1NTM1IGYgCjAwMDAwMDAwMDkgMDAwMDAgbiAKMDAwMDAwMDA1OCAwMDAwMCBuIAowMDAwMDAwMTE1IDAwMDAwIG4gCjAwMDAwMDAyNDEgMDAwMDAgbiAKMDAwMDAwMDU3MSAwMDAwMCBuIAp0cmFpbGVyIDw8IC9TaXplIDYgL1Jvb3QgMSAwIFIgPj4Kc3RhcnR4cmVmCjY0MQolJUVPRg==";

    [Fact]
    public async Task RagPipeline_MinimalPdfUpload_ExtractsAndAnswers()
    {
        var store = new InMemoryVectorStore();
        var rag = new RagService(
            new PdfTextExtractor(),
            new LocalHashEmbeddingService(),
            store,
            new SemanticKernelAnswerService(null, null, null));

        var bytes = Convert.FromBase64String(MinimalPdfBase64);
        using var stream = new MemoryStream(bytes);
        var doc = await rag.IngestAsync(stream, "docchat-test.pdf", bytes.Length);
        Assert.Equal(1, doc.Pages);
        Assert.True(doc.Chunks >= 1);

        var answer = await rag.AskAsync("What is the secret code word in the document?");
        Assert.NotEmpty(answer.Citations);
        Assert.Equal("docchat-test.pdf", answer.Citations[0].DocumentName);
        Assert.Contains("MangoTiger42", answer.Answer);
    }

    [Fact]
    public void Extractor_CorruptPdf_ThrowsClearErrorNotCrash()
    {
        var extractor = new PdfTextExtractor();
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("this is not a pdf at all"));
        var ex = Assert.Throws<InvalidOperationException>(() => extractor.Extract(stream, "broken.pdf"));
        Assert.Contains("No readable text", ex.Message);
    }

    // Regression test: a legacy-font/scanned PDF whose extracted "text"
    // is binary garbage must be rejected with a clear error, never
    // indexed (live incident: 1299-page Hindi Gita showed "1 pages,
    // 18 chunks" and answers were garbled binary).
    [Fact]
    public void Extractor_GarbageTextPdf_ThrowsClearErrorNotIndexed()
    {
        // Content stream shows a string full of control/symbol bytes,
        // mimicking compressed-stream garbage from a legacy-font PDF.
        var garbage = string.Concat(Enumerable.Repeat("\\001\\002\\177\\200\\377\\376$%^&*~|<>", 40));
        var bytes = BuildPdf(new[] { $"BT /F1 14 Tf 50 800 Td ({garbage}) Tj ET" });
        var extractor = new PdfTextExtractor();
        using var stream = new MemoryStream(bytes);
        var ex = Assert.Throws<InvalidOperationException>(() => extractor.Extract(stream, "legacy-font.pdf"));
        Assert.Contains("No readable text", ex.Message);
        Assert.Contains("legacy non-Unicode font", ex.Message);
    }

    [Fact]
    public async Task RagPipeline_MultiPagePdf_ReportsTruePageCount()
    {
        var store = new InMemoryVectorStore();
        var rag = new RagService(
            new PdfTextExtractor(),
            new LocalHashEmbeddingService(),
            store,
            new SemanticKernelAnswerService(null, null, null));

        var bytes = BuildPdf(new[]
        {
            "BT /F1 14 Tf 50 800 Td (Alpha page one about leave policy and holidays) Tj ET",
            "BT /F1 14 Tf 50 800 Td (Beta page two about salary and bonus payment) Tj ET",
            "BT /F1 14 Tf 50 800 Td (Gamma page three about travel and hotel booking) Tj ET",
        });
        using var stream = new MemoryStream(bytes);
        var doc = await rag.IngestAsync(stream, "three-pages.pdf", bytes.Length);
        // True page count must be reported even though this hand-built
        // fixture only yields extractable text via fallback paths.
        Assert.Equal(3, doc.Pages);
        Assert.True(doc.Chunks >= 1);
    }

    // Minimal multi-page PDF builder for tests (Helvetica, no /Encoding).
    private static byte[] BuildPdf(string[] pageContents)
    {
        var objects = new List<string>();
        var kids = string.Join(' ', Enumerable.Range(0, pageContents.Length).Select(i => $"{3 + i * 2} 0 R"));
        objects.Add("<< /Type /Catalog /Pages 2 0 R >>");
        objects.Add($"<< /Type /Pages /Kids [{kids}] /Count {pageContents.Length} >>");
        var fontObj = 3 + pageContents.Length * 2;
        for (var i = 0; i < pageContents.Length; i++)
        {
            objects.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 842] " +
                        $"/Contents {4 + i * 2} 0 R /Resources << /Font << /F1 {fontObj} 0 R >> >> >>");
            objects.Add($"<< /Length {pageContents[i].Length} >>\nstream\n{pageContents[i]}\nendstream");
        }
        objects.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>");

        var sb = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var i = 0; i < objects.Count; i++)
        {
            offsets.Add(sb.Length);
            sb.Append($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }
        var xref = sb.Length;
        sb.Append($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (var o in offsets) sb.Append($"{o:D10} 00000 n \n");
        sb.Append($"trailer << /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF");
        return Encoding.Latin1.GetBytes(sb.ToString());
    }

    [Fact]
    public async Task ClearAll_And_DeleteDocument_ZeroEverything()
    {
        var store = new InMemoryVectorStore();
        var rag = new RagService(
            new PdfTextExtractor(),
            new LocalHashEmbeddingService(),
            store,
            new SemanticKernelAnswerService(null, null, null));

        var text = "Employees are entitled to 24 days of annual leave every year.";
        using var s1 = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var doc1 = await rag.IngestAsync(s1, "one.txt", text.Length);
        using var s2 = new MemoryStream(Encoding.UTF8.GetBytes(text));
        await rag.IngestAsync(s2, "two.txt", text.Length);
        await rag.AskAsync("How many leave days?");
        Assert.Equal(2, store.Documents.Count);
        Assert.True(store.ChunkCount > 0);
        Assert.NotEmpty(rag.History);

        Assert.True(rag.DeleteDocument(doc1.Id));
        Assert.Single(store.Documents);
        Assert.False(rag.DeleteDocument(doc1.Id));

        rag.ClearAll();
        Assert.Empty(store.Documents);
        Assert.Equal(0, store.ChunkCount);
        Assert.Empty(rag.History);
        var stats = rag.Stats();
        Assert.Equal(0, stats.Documents);
        Assert.Equal(0, stats.Chunks);
        Assert.Equal(0, stats.Questions);
    }
}
