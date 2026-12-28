using DocChat.Core;
using Microsoft.SemanticKernel;

namespace DocChat.Infrastructure;

/// <summary>
/// Answer generation with Semantic Kernel + Azure OpenAI chat completion.
/// The prompt forces grounding: answer ONLY from the retrieved chunks, so
/// the model cannot invent facts outside the user's documents.
/// When Azure OpenAI is not configured, an extractive fallback returns the
/// most relevant chunk text — the demo still works end to end.
/// </summary>
public class SemanticKernelAnswerService : IAnswerService
{
    private readonly Kernel? _kernel;

    public SemanticKernelAnswerService(string? endpoint, string? apiKey, string? chatDeployment)
    {
        if (!string.IsNullOrWhiteSpace(endpoint) && !string.IsNullOrWhiteSpace(apiKey)
            && !string.IsNullOrWhiteSpace(chatDeployment))
        {
            _kernel = Kernel.CreateBuilder()
                .AddAzureOpenAIChatCompletion(chatDeployment, endpoint, apiKey)
                .Build();
        }
    }

    public async Task<string> AnswerAsync(string question, IReadOnlyList<DocumentChunk> context, CancellationToken ct = default)
    {
        if (context.Count == 0)
            return "I could not find anything about that in your documents. Try uploading a relevant file first.";

        if (_kernel is null)
        {
            // Extractive fallback (no API key): quote the best-matching chunk.
            var best = context[0].Text;
            var snippet = best.Length > 420 ? best[..420] + "…" : best;
            return $"Based on your documents: {snippet}";
        }

        var sources = string.Join("\n\n", context.Select((c, i) =>
            $"[Source {i + 1}: {c.DocumentName}, page {c.Page}]\n{c.Text}"));
        var prompt = $"""
            You are DocChat, an assistant that answers ONLY from the sources below.
            If the sources do not contain the answer, say so plainly.
            Cite sources like [Source 1] after each claim.

            Sources:
            {sources}

            Question: {question}
            Answer:
            """;
        var result = await _kernel.InvokePromptAsync(prompt, cancellationToken: ct);
        return result.ToString().Trim();
    }
}
