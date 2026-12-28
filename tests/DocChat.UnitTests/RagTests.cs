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
}
