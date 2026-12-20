using BizConnect.Auth;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.API.Security;

// IAM grants no role/scope in its access JWT. This local check is followed by uncached
// IAM account/session and context checks; signature validity never grants business authority.
public sealed class IamTokenValidator(IConfiguration configuration)
{
    private static readonly IamUserTokenValidationOptions Options = new()
    {
        Section = "InsightsUserAuthentication",
        MaximumLifetime = TimeSpan.FromHours(1),
        Unconfigured = () => new InsightsFailure(InsightsFailureKind.Unavailable, "TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED")
    };

    public async Task<Guid> AccountAsync(string bearer, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return await IamUserTokenValidator.ValidateAsync(bearer, configuration, Options, ct)
            ?? throw new InsightsFailure(InsightsFailureKind.Unauthenticated, "UNAUTHORIZED");
    }
}
