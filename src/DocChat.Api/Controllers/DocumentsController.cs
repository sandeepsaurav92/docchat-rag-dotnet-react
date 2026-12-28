using DocChat.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocChat.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/documents")]
public class DocumentsController(RagService rag, InMemoryVectorStore store, ILogger<DocumentsController> logger) : ControllerBase
{
    [HttpGet]
    public IActionResult List() => Ok(store.Documents);

    /// <summary>Delete one document and its indexed chunks.</summary>
    [HttpDelete("{id:guid}")]
    public IActionResult Delete(Guid id) =>
        rag.DeleteDocument(id)
            ? Ok(new { message = "Document deleted.", documents = store.Documents.Count, chunks = store.ChunkCount })
            : NotFound(new { message = "Document not found." });

    /// <summary>Clear everything: all documents, chunks and chat history back to zero.</summary>
    [HttpDelete]
    public IActionResult ClearAll()
    {
        rag.ClearAll();
        return Ok(new { message = "All documents cleared.", documents = 0, chunks = 0, messages = 0 });
    }

    /// <summary>Upload a PDF/text file: extract -> chunk -> embed -> index.</summary>
    [HttpPost]
    [RequestSizeLimit(25 * 1024 * 1024)]
    public async Task<IActionResult> Upload(IFormFile file, CancellationToken ct)
    {
        if (file.Length == 0) return BadRequest(new { message = "Empty file." });
        try
        {
            await using var stream = file.OpenReadStream();
            var info = await rag.IngestAsync(stream, file.FileName, file.Length, ct);
            return Ok(info);
        }
        catch (InvalidOperationException ex)
        {
            // e.g. PDF with no extractable text (scanned/image-only).
            logger.LogWarning(ex, "Upload rejected for {FileName}", file.FileName);
            return UnprocessableEntity(new { message = ex.Message });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Upload failed for {FileName}", file.FileName);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { message = "Upload failed while processing this file. Please try a different PDF or a .txt file." });
        }
    }
}
