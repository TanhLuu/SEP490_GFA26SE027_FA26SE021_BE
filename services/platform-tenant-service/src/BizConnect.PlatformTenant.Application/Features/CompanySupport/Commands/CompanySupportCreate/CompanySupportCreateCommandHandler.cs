using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.CompanySupport.Commands.CompanySupportCreate;
public sealed class CompanySupportCreateCommandHandler(ICurrentAccount account, TimeProvider clock, ICompanySupportRelations relations, IAssociationSupportInbox inbox, MediatR.ISender usecases) : IRequestHandler<CompanySupportCreateCommand, SupportRequestResponse>
{
    public async Task<SupportRequestResponse> Handle(CompanySupportCreateCommand message, CancellationToken token)
    {
        Guid companyId = message.companyId;
        CreateSupportRequest request = message.request;
        CancellationToken ct = token;
        var owner = Owner(companyId);
        if (request.RecipientTenantId is { } recipient && !(await inbox.RecipientsAsync(await relations.TenantIdsAsync(companyId, ct), ct)).Any(x => x.TenantId == recipient))
            throw new ForbiddenException("The company has no support relationship with this association.");
        return await usecases.Send(new BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Commands.CreateSupportTicket.CreateSupportTicketCommand(companyId, owner, request, clock.GetUtcNow(), true), ct);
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
