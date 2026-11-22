using MediatR;

using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetCompanySupportRecipients;
public sealed class GetCompanySupportRecipientsQueryHandler(ICurrentAccount account, ICompanySupportRelations relations, IAssociationSupportInbox inbox) : IRequestHandler<GetCompanySupportRecipientsQuery, IReadOnlyList<SupportRecipient>>
{
    public async Task<IReadOnlyList<SupportRecipient>> Handle(GetCompanySupportRecipientsQuery message, CancellationToken ct)
    {
        Guid companyId = message.companyId;
        Owner(companyId);
        return await inbox.RecipientsAsync(await relations.TenantIdsAsync(companyId, ct), ct);
    }

    private Guid Owner(Guid companyId)
    {
        if (companyId == Guid.Empty || account.IsSuperAdmin || account.CompanyId != companyId || !account.Roles.Contains("BUSINESS_OWNER", StringComparer.OrdinalIgnoreCase))
            throw new ForbiddenException("The company owner is required.");
        return account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");
    }
}
