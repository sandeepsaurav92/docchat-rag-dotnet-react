using DocChat.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocChat.Api.Controllers;

public record ChatRequest(string Question, int TopK = 4);

[ApiController]
[Authorize]
[Route("api/chat")]
public class ChatController(RagService rag) : ControllerBase
{
    /// <summary>Ask a question; answer is grounded in retrieved chunks with citations.</summary>
    [HttpPost]
    public async Task<IActionResult> Ask(ChatRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Question))
            return BadRequest(new { message = "Question is required." });
        var exchange = await rag.AskAsync(request.Question, Math.Clamp(request.TopK, 1, 10), ct);
        return Ok(new
        {
            id = exchange.Id,
            role = "assistant",
            content = exchange.Answer,
            citations = exchange.Citations,
        });
    }

    [HttpGet("history")]
    public IActionResult History() => Ok(rag.History);
}
