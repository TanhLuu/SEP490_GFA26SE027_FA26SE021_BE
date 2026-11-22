using MediatR;

using static BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.AssociationRegistrationRules;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.Queries.GetAssociationRegistration;
public sealed class GetAssociationRegistrationQueryHandler(IAssociationRegistrationStore repository, ICurrentAccount currentAccount) : IRequestHandler<GetAssociationRegistrationQuery, AssociationRegistrationResponse>
{
    public async Task<AssociationRegistrationResponse> Handle(GetAssociationRegistrationQuery message, CancellationToken cancellationToken)
    {
        Guid registrationId = message.RegistrationId;
        var accountId = GetCurrentAccountId();
        var registration = await repository.GetOwnedDetailsAsync(registrationId, accountId, cancellationToken) ?? throw RegistrationNotFound(registrationId);
        var activation = await repository.GetActivationStatesAsync(accountId, [registrationId], cancellationToken);
        return Map(registration)with
        {
            Activation = activation.GetValueOrDefault(registrationId)
        };
    }

    private Guid GetCurrentAccountId() => currentAccount.AccountId ?? throw new ForbiddenException("A valid authenticated account ID is required.");
}
