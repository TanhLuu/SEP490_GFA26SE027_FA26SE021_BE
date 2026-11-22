using MediatR;

using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.CreateCompanySupportRequest;
public sealed class CreateCompanySupportRequestCommandHandler(ICurrentAccount account, TimeProvider clock, ICompanySupportRelations relations, IAssociationSupportInbox inbox, SupportRequestsActions supportRequestsActions) : IRequestHandler<CreateCompanySupportRequestCommand, SupportRequestResponse>
{
    public async Task<SupportRequestResponse> Handle(CreateCompanySupportRequestCommand message, CancellationToken ct)
    {
        Guid companyId = message.companyId;
        CreateSupportRequest request = message.request;
        var owner = Owner(companyId);
        if (request.RecipientTenantId is { } recipient && !(await inbox.RecipientsAsync(await relations.TenantIdsAsync(companyId, ct), ct)).Any(x => x.TenantId == recipient))
            throw new ForbiddenException("The company has no support relationship with this association.");
        return await supportRequestsActions.CreateSupportTicketAsync(companyId, owner, request, clock.GetUtcNow(), true, ct);
    }

    private Guid Owner(Guid companyId)
    {
        if (companyId == Guid.Empty || account.IsSuperAdmin || account.CompanyId != companyId || !account.Roles.Contains("BUSINESS_OWNER", StringComparer.OrdinalIgnoreCase))
            throw new ForbiddenException("The company owner is required.");
        return account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");
    }

    private async Task<IReadOnlyList<SupportRecipient>> RecipientsAsync(Guid companyId, CancellationToken ct)
    {
        Owner(companyId);
        return await inbox.RecipientsAsync(await relations.TenantIdsAsync(companyId, ct), ct);
    }
}
