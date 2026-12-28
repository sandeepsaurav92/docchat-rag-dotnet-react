namespace DocChat.Core;

// Turns text into a vector of numbers that captures its meaning.
// Two implementations: Azure OpenAI (production) and a local hash-based
// fallback so the project runs with no API keys at all.
public interface IEmbeddingService
{
    Task<float[]> EmbedAsync(string text, CancellationToken ct = default);
}

// Stores chunks and finds the most similar ones to a query vector.
// In-memory today; the same interface fits pgvector / Azure AI Search later.
public interface IVectorStore
{
    void Add(DocumentChunk chunk);
    IReadOnlyList<(DocumentChunk Chunk, double Score)> Search(float[] queryVector, int topK);
    IReadOnlyList<DocumentInfo> Documents { get; }
    int ChunkCount { get; }
}

// Result of text extraction: the usable per-page text plus the true
// page count of the document (which can exceed Pages.Count when some
// pages yield no usable text, e.g. scanned or legacy-font pages).
public record ExtractionResult(IReadOnlyList<(int Page, string Text)> Pages, int PageCount);

// Extracts text page-by-page from an uploaded file.
public interface IDocumentTextExtractor
{
    ExtractionResult Extract(Stream stream, string fileName);
}

// Produces the final answer from retrieved chunks (Semantic Kernel + Azure
// OpenAI when configured, extractive fallback otherwise).
public interface IAnswerService
{
    Task<string> AnswerAsync(string question, IReadOnlyList<DocumentChunk> context, CancellationToken ct = default);
}
