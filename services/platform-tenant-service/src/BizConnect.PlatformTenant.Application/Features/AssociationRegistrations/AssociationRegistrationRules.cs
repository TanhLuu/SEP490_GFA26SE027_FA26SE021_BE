using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
public static class AssociationRegistrationRules
{
    internal static NotFoundException RegistrationNotFound(Guid id) => new($"Association registration '{id}' was not found.");
    internal static AssociationRegistrationResponse Map(AssociationRegistration registration) => new(registration.AssociationRegistrationId, registration.SubmittedByAccountId, registration.LegalName, registration.ShortName, registration.ContactEmail, registration.ContactPhone, registration.AddressText, registration.RepresentativeName, registration.RepresentativeEmail, MapPlanVersion(registration.RequestedPlanVersion), registration.Status, registration.ApprovedTenantId, registration.EstablishedAt, registration.EstablishedByAccountId, registration.CreatedAt, registration.UpdatedAt, registration.Version, registration.History.OrderBy(item => item.ChangedAt).Select(MapHistory).ToArray());
    internal static RequestedPlanVersionResponse? MapPlanVersion(PlanVersion? version) => version is null ? null : new RequestedPlanVersionResponse(version.PlanVersionId, version.PlanId, version.Plan.Code, version.Plan.Name, version.VersionNo, version.PriceAmount, version.BillingPeriod, version.EffectiveFrom, version.EffectiveTo);
    internal static AssociationRegistrationHistoryResponse MapHistory(AssociationRegistrationHistory history) => new(history.AssociationRegistrationHistoryId, history.FromStatus, history.ToStatus, history.ChangedByAccountId, history.ChangedAt);
}
