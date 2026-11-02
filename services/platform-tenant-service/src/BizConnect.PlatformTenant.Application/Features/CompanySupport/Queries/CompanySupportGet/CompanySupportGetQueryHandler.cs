using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.CompanySupport.Queries.CompanySupportGet;
public sealed class CompanySupportGetQueryHandler(ISupportRequestStore requests, ICurrentAccount account) : IRequestHandler<CompanySupportGetQuery, SupportRequestResponse>
{
    public Task<SupportRequestResponse> Handle(CompanySupportGetQuery message, CancellationToken token)
    {
        Guid companyId = message.companyId;
        Guid requestId = message.requestId;
        CancellationToken ct = token;
        return OwnedAsync(companyId, requestId, ct);
    }

    private async Task<SupportRequestResponse> OwnedAsync(Guid companyId, Guid requestId, CancellationToken ct)
    {
        Owner(companyId);
        return await requests.GetCompanyRequestAsync(companyId, requestId, ct) ?? throw new NotFoundException($"SupportRequest '{requestId}' was not found.");
    }

    private Guid Owner(Guid companyId)
    {
        if (companyId == Guid.Empty || account.IsSuperAdmin || account.CompanyId != companyId || !account.Roles.Contains("BUSINESS_OWNER", StringComparer.OrdinalIgnoreCase))
            throw new ForbiddenException("The company owner is required.");
        return account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");
    }
}
