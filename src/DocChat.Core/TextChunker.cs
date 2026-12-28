namespace DocChat.Core;

/// <summary>
/// Splits page text into overlapping chunks. Overlap matters: a sentence cut
/// in half at a chunk boundary still appears whole in the neighbouring chunk.
/// </summary>
public static class TextChunker
{
    public static IReadOnlyList<string> Chunk(string text, int chunkSize = 900, int overlap = 150)
    {
        var clean = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var chunks = new List<string>();
        if (clean.Length == 0) return chunks;
        var step = Math.Max(1, chunkSize - overlap);
        for (var start = 0; start < clean.Length; start += step)
        {
            var length = Math.Min(chunkSize, clean.Length - start);
            chunks.Add(clean.Substring(start, length));
            if (start + length >= clean.Length) break;
        }
        return chunks;
    }

    /// <summary>Cosine similarity between two vectors: 1 = identical meaning.</summary>
    public static double CosineSimilarity(float[] a, float[] b)
    {
        double dot = 0, normA = 0, normB = 0;
        for (var i = 0; i < Math.Min(a.Length, b.Length); i++)
        {
            dot += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }
        if (normA == 0 || normB == 0) return 0;
        return dot / (Math.Sqrt(normA) * Math.Sqrt(normB));
    }
}
