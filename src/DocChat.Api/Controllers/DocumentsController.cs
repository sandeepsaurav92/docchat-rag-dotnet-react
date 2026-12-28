using DocChat.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocChat.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/documents")]
public class DocumentsController(RagService rag, InMemoryVectorStore store) : ControllerBase
{
    [HttpGet]
    public IActionResult List() => Ok(store.Documents);

    /// <summary>Upload a PDF/text file: extract -> chunk -> embed -> index.</summary>
    [HttpPost]
    [RequestSizeLimit(25 * 1024 * 1024)]
    public async Task<IActionResult> Upload(IFormFile file, CancellationToken ct)
    {
        if (file.Length == 0) return BadRequest(new { message = "Empty file." });
        await using var stream = file.OpenReadStream();
        var info = await rag.IngestAsync(stream, file.FileName, file.Length, ct);
        return Ok(info);
    }
}
