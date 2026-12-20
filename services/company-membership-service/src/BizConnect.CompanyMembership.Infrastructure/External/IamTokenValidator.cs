using BizConnect.Auth;
using Microsoft.Extensions.Configuration;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Infrastructure.External;
// IAM grants no role/scope in its access JWT. This local check is followed by uncached
// IAM account/session and context checks; signature validity never grants business authority.
public sealed class IamTokenValidator(IConfiguration configuration)
{
    private static readonly IamUserTokenValidationOptions Options = new()
    {
        Section = "CompanyUserAuthentication",
        // This service never enforced an upper bound on exp - iat; kept as it was.
        MaximumLifetime = null,
        Unconfigured = () => new BusinessException(503, "TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED")
    };

    public async Task<Guid> AccountAsync(string bearer, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return await IamUserTokenValidator.ValidateAsync(bearer, configuration, Options, ct)
            ?? throw new BusinessException(401, "UNAUTHORIZED");
    }
}
