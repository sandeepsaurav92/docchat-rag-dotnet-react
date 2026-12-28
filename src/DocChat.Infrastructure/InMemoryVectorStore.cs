using System.Collections.Concurrent;
using DocChat.Core;

namespace DocChat.Infrastructure;

/// <summary>
/// Thread-safe in-memory vector store. Search is a linear cosine scan —
/// fine for thousands of chunks; swap for pgvector behind the same
/// interface when the corpus grows.
/// </summary>
public class InMemoryVectorStore : IVectorStore
{
    private readonly ConcurrentBag<DocumentChunk> _chunks = new();
    private readonly ConcurrentDictionary<Guid, DocumentInfo> _documents = new();

    public void Add(DocumentChunk chunk) => _chunks.Add(chunk);
    public void RegisterDocument(DocumentInfo doc) => _documents[doc.Id] = doc;
    public IReadOnlyList<DocumentInfo> Documents =>
        _documents.Values.OrderByDescending(d => d.UploadedAt).ToList();
    public int ChunkCount => _chunks.Count;

    public IReadOnlyList<(DocumentChunk Chunk, double Score)> Search(float[] queryVector, int topK) =>
        _chunks
            .Select(c => (Chunk: c, Score: TextChunker.CosineSimilarity(queryVector, c.Embedding)))
            .OrderByDescending(x => x.Score)
            .Take(topK)
            .ToList();
}
