using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.AssociationRegistrationRules;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.Queries.GetById;
public sealed class GetByIdQueryHandler(IAssociationRegistrationStore repository, ICurrentAccount currentAccount) : IRequestHandler<GetByIdQuery, AssociationRegistrationResponse>
{
    public async Task<AssociationRegistrationResponse> Handle(GetByIdQuery message, CancellationToken token)
    {
        Guid registrationId = message.RegistrationId;
        CancellationToken cancellationToken = token;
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
