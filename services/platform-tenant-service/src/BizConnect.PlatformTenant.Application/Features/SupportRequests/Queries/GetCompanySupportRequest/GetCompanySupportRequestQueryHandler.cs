using MediatR;

using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetCompanySupportRequest;
public sealed class GetCompanySupportRequestQueryHandler(ISupportRequestStore requests, ICurrentAccount account) : IRequestHandler<GetCompanySupportRequestQuery, SupportRequestResponse>
{
    public async Task<SupportRequestResponse> Handle(GetCompanySupportRequestQuery message, CancellationToken ct)
    {
        Guid companyId = message.companyId;
        Guid requestId = message.requestId;
        return SupportRules.View(await OwnedAsync(companyId, requestId, ct));
    }

    private async Task<SupportRequestData> OwnedAsync(Guid companyId, Guid requestId, CancellationToken ct)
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
