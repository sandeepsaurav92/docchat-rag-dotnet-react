using DocChat.Core;

namespace DocChat.Infrastructure;

/// <summary>
/// The RAG pipeline in one place:
///   Ingest: extract pages -> chunk -> embed -> store.
///   Ask:    embed question -> vector search top-K -> grounded answer + citations.
/// </summary>
public class RagService(
    IDocumentTextExtractor extractor,
    IEmbeddingService embeddings,
    InMemoryVectorStore store,
    IAnswerService answers)
{
    private readonly List<ChatExchange> _history = new();
    private readonly object _historyLock = new();

    public async Task<DocumentInfo> IngestAsync(Stream stream, string fileName, long sizeBytes, CancellationToken ct = default)
    {
        var extraction = extractor.Extract(stream, fileName);
        var pages = extraction.Pages;
        var documentId = Guid.NewGuid();
        var chunkCount = 0;
        foreach (var (page, text) in pages)
        {
            foreach (var chunkText in TextChunker.Chunk(text))
            {
                var vector = await embeddings.EmbedAsync(chunkText, ct);
                store.Add(new DocumentChunk(Guid.NewGuid(), documentId, fileName, page, chunkText, vector));
                chunkCount++;
            }
        }
        var info = new DocumentInfo(documentId, fileName, extraction.PageCount, chunkCount,
            Math.Max(1, sizeBytes / 1024), DateTime.UtcNow, "Indexed");
        store.RegisterDocument(info);
        return info;
    }

    public async Task<ChatExchange> AskAsync(string question, int topK = 4, CancellationToken ct = default)
    {
        var queryVector = await embeddings.EmbedAsync(question, ct);
        var hits = store.Search(queryVector, topK);
        var answer = await answers.AnswerAsync(question, hits.Select(h => h.Chunk).ToList(), ct);
        var citations = hits.Select(h => new Citation(
            h.Chunk.DocumentName, h.Chunk.Page,
            h.Chunk.Text.Length > 220 ? h.Chunk.Text[..220] + "…" : h.Chunk.Text,
            Math.Round(h.Score, 3))).ToList();
        var exchange = new ChatExchange(Guid.NewGuid(), question, answer, DateTime.UtcNow, citations);
        lock (_historyLock) _history.Add(exchange);
        return exchange;
    }

    /// <summary>Delete one document (and its chunks). False if unknown.</summary>
    public bool DeleteDocument(Guid documentId) => store.RemoveDocument(documentId);

    /// <summary>Zero everything: all documents, chunks and chat history.</summary>
    public void ClearAll()
    {
        store.Clear();
        lock (_historyLock) _history.Clear();
    }

    public IReadOnlyList<ChatExchange> History
    {
        get { lock (_historyLock) return _history.OrderByDescending(h => h.AskedAt).ToList(); }
    }

    public AdminStats Stats()
    {
        var history = History;
        var top = history
            .SelectMany(h => h.Citations.Select(c => c.DocumentName).Distinct())
            .GroupBy(name => name)
            .Select(g => new TopDocument(g.Key, g.Count()))
            .OrderByDescending(t => t.Questions)
            .Take(5)
            .ToList();
        return new AdminStats(store.Documents.Count, store.ChunkCount, history.Count, 1, top);
    }
}
