using Microsoft.AspNetCore.Mvc;

namespace BizConnect.InsightsAudit.API.Controllers;

[ApiController]
[Microsoft.AspNetCore.Authorization.Authorize]
[Route("api/system")]
public sealed class SystemController : ControllerBase
{
    [HttpGet("info")]
    public IActionResult Info() => Ok(new { service = "InsightsAudit", status = "Running" });
}

