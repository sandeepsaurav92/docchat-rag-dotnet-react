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
        Assert.Contains("No extractable text", ex.Message);
    }
}
