using Microsoft.AspNetCore.Mvc;

namespace BizConnect.Notification.API.Controllers;

[ApiController]
[Route("api/system")]
public sealed class SystemController : ControllerBase
{
    [HttpGet("info")]
    public IActionResult Info() => Ok(new { service = "Notification", status = "Running", emailDelivery = "SMTP_TRANSPORT_IMPLEMENTED", externalSmtpVerification = "NOT_VERIFIED", phase = "DeliveryCore" });
}
