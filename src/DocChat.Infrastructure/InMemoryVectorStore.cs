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
    private readonly ConcurrentDictionary<Guid, DocumentChunk> _chunks = new();
    private readonly ConcurrentDictionary<Guid, DocumentInfo> _documents = new();

    public void Add(DocumentChunk chunk) => _chunks[chunk.Id] = chunk;
    public void RegisterDocument(DocumentInfo doc) => _documents[doc.Id] = doc;
    public IReadOnlyList<DocumentInfo> Documents =>
        _documents.Values.OrderByDescending(d => d.UploadedAt).ToList();
    public int ChunkCount => _chunks.Count;

    /// <summary>Remove one document and all its chunks. False if unknown.</summary>
    public bool RemoveDocument(Guid documentId)
    {
        if (!_documents.TryRemove(documentId, out _)) return false;
        foreach (var chunk in _chunks.Values.Where(c => c.DocumentId == documentId))
            _chunks.TryRemove(chunk.Id, out _);
        return true;
    }

    /// <summary>Remove every document and chunk (back to zero).</summary>
    public void Clear()
    {
        _chunks.Clear();
        _documents.Clear();
    }

    public IReadOnlyList<(DocumentChunk Chunk, double Score)> Search(float[] queryVector, int topK) =>
        _chunks.Values
            .Select(c => (Chunk: c, Score: TextChunker.CosineSimilarity(queryVector, c.Embedding)))
            .OrderByDescending(x => x.Score)
            .Take(topK)
            .ToList();
}
