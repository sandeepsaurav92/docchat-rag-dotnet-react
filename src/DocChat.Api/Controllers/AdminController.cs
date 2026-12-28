using DocChat.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocChat.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/admin")]
public class AdminController(RagService rag) : ControllerBase
{
    [HttpGet("stats")]
    public IActionResult Stats() => Ok(rag.Stats());
}
