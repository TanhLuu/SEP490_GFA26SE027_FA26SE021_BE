using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.CompanySupport.Queries.CompanySupportRecipients;
public sealed class CompanySupportRecipientsQueryHandler(ICurrentAccount account, ICompanySupportRelations relations, IAssociationSupportInbox inbox) : IRequestHandler<CompanySupportRecipientsQuery, IReadOnlyList<SupportRecipient>>
{
    public async Task<IReadOnlyList<SupportRecipient>> Handle(CompanySupportRecipientsQuery message, CancellationToken token)
    {
        Guid companyId = message.companyId;
        CancellationToken ct = token;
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
