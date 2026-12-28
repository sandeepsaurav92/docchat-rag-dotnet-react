using DocChat.Core;

namespace DocChat.Infrastructure;

/// <summary>
/// Zero-dependency embedding fallback: hashes each word into a fixed-size
/// vector (bag-of-words). Not as smart as a real embedding model, but it
/// makes the whole RAG pipeline runnable and testable with no API keys.
/// </summary>
public class LocalHashEmbeddingService : IEmbeddingService
{
    public const int Dimensions = 384;

    public Task<float[]> EmbedAsync(string text, CancellationToken ct = default)
    {
        var vector = new float[Dimensions];
        foreach (var word in Tokenize(text))
        {
            var hash = StableHash(word);
            vector[Math.Abs(hash) % Dimensions] += 1f;
        }
        var norm = Math.Sqrt(vector.Sum(v => v * v));
        if (norm > 0)
            for (var i = 0; i < vector.Length; i++) vector[i] = (float)(vector[i] / norm);
        return Task.FromResult(vector);
    }

    internal static IEnumerable<string> Tokenize(string text) =>
        text.ToLowerInvariant()
            .Split(new[] { ' ', '\n', '\r', '\t', '.', ',', ';', ':', '!', '?', '(', ')', '"', '\'' },
                StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length > 2);

    // FNV-1a: stable across runs, unlike string.GetHashCode().
    internal static int StableHash(string s)
    {
        unchecked
        {
            var hash = (int)2166136261;
            foreach (var c in s) { hash ^= c; hash *= 16777619; }
            return hash;
        }
    }
}
