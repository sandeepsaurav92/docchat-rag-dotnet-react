using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using DocChat.Core;

namespace DocChat.Infrastructure;

/// <summary>
/// Production embeddings via the Azure OpenAI REST API
/// (text-embedding-3-small by default). Enabled by appsettings:
///   "AzureOpenAI": { "Endpoint": "...", "ApiKey": "...", "EmbeddingDeployment": "..." }
/// </summary>
public class AzureOpenAiEmbeddingService(HttpClient http, string endpoint, string apiKey, string deployment)
    : IEmbeddingService
{
    public async Task<float[]> EmbedAsync(string text, CancellationToken ct = default)
    {
        var url = $"{endpoint.TrimEnd('/')}/openai/deployments/{deployment}/embeddings?api-version=2024-02-01";
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Add("api-key", apiKey);
        request.Content = new StringContent(
            JsonSerializer.Serialize(new { input = text }), Encoding.UTF8, "application/json");
        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return doc.RootElement.GetProperty("data")[0].GetProperty("embedding")
            .EnumerateArray().Select(e => e.GetSingle()).ToArray();
    }
}
