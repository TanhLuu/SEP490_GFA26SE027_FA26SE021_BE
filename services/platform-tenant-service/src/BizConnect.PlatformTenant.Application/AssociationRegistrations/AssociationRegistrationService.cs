using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.AssociationRegistrations;

// Records are retained for assigned-administrator discovery, initial billing and history.
// Association creation goes exclusively through the Super Admin managed-tenant flow.
public sealed class AssociationRegistrationService(
    IAssociationRegistrationRepository repository,
    ICurrentAccount currentAccount) : IAssociationRegistrationService
{
    public async Task<AssociationRegistrationResponse> GetMineByIdAsync(
        Guid registrationId,
        CancellationToken cancellationToken)
    {
        var accountId = GetCurrentAccountId();
        var registration = await repository.GetOwnedDetailsAsync(registrationId, accountId, cancellationToken)
            ?? throw RegistrationNotFound(registrationId);
        var activation = await repository.GetActivationStatesAsync(accountId, [registrationId], cancellationToken);
        return Map(registration) with { Activation = activation.GetValueOrDefault(registrationId) };
    }

    private Guid GetCurrentAccountId() => currentAccount.AccountId
        ?? throw new ForbiddenException("A valid authenticated account ID is required.");

    private static NotFoundException RegistrationNotFound(Guid id) =>
        new($"Association registration '{id}' was not found.");

    private static AssociationRegistrationResponse Map(AssociationRegistration registration) =>
        new(
            registration.AssociationRegistrationId,
            registration.SubmittedByAccountId,
            registration.LegalName,
            registration.ShortName,
            registration.ContactEmail,
            registration.ContactPhone,
            registration.AddressText,
            registration.RepresentativeName,
            registration.RepresentativeEmail,
            MapPlanVersion(registration.RequestedPlanVersion),
            registration.Status,
            registration.ApprovedTenantId,
            registration.EstablishedAt,
            registration.EstablishedByAccountId,
            registration.CreatedAt,
            registration.UpdatedAt,
            registration.Version,
            registration.History.OrderBy(item => item.ChangedAt).Select(MapHistory).ToArray());

    private static RequestedPlanVersionResponse? MapPlanVersion(PlanVersion? version) =>
        version is null
            ? null
            : new RequestedPlanVersionResponse(
                version.PlanVersionId,
                version.PlanId,
                version.Plan.Code,
                version.Plan.Name,
                version.VersionNo,
                version.PriceAmount,
                version.BillingPeriod,
                version.EffectiveFrom,
                version.EffectiveTo);

    private static AssociationRegistrationHistoryResponse MapHistory(
        AssociationRegistrationHistory history) =>
        new(
            history.AssociationRegistrationHistoryId,
            history.FromStatus,
            history.ToStatus,
            history.Reason,
            history.ChangedByAccountId,
            history.ChangedAt);
}
