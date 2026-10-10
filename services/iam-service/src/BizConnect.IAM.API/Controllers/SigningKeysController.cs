using BizConnect.IAM.Infrastructure.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.IAM.API.Controllers;

[ApiController]
[AllowAnonymous]
public sealed class SigningKeysController(IRsaSigningKeys keys) : ControllerBase
{
    [HttpGet("/.well-known/jwks.json")]
    public IActionResult Get()
    {
        // Explicit public-only export: never serialize the signing key or its private parameters.
        var parameters = keys.PublicKey.Rsa?.ExportParameters(false) ?? keys.PublicKey.Parameters;
        return Ok(new { keys = new[] { new {
            kty = "RSA", use = "sig", alg = SecurityAlgorithms.RsaSha256, kid = keys.PublicKey.KeyId,
            n = Base64UrlEncoder.Encode(parameters.Modulus!), e = Base64UrlEncoder.Encode(parameters.Exponent!)
        } } });
    }
}
