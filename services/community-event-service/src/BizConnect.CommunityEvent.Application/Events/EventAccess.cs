using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Events;

namespace BizConnect.CommunityEvent.Application.Events;

public sealed record EventParticipantContext(Guid TenantId, Guid AccountId, Guid CompanyId, bool CompanyUsable,
    Guid? MembershipId, bool MembershipActive);
public interface IEventParticipantBoundary
{
    Task<EventParticipantContext> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct);
}
public interface IEventFeeConfigurationBoundary
{
    Task<bool> HasValidConfigurationAsync(Guid tenantId, Guid eventId, CancellationToken ct);
}
public sealed class EventPaymentConflictException(string code) : Exception(code == "EVENT_PAYMENT_ALREADY_COLLECTED" ? "Sự kiện đã có khoản phí được thanh toán nên không thể hủy." : code)
{
    public string Code { get; } = code;
}
public interface IEventPaymentCancellation
{
    Task CancelUnpaidAsync(Guid tenant, Guid operation, IReadOnlyList<Guid> registrations, CancellationToken ct);
}
public sealed class UnavailableEventBoundary : IEventParticipantBoundary, IEventFeeConfigurationBoundary, IEventPaymentCancellation
{
    public Task CancelUnpaidAsync(Guid tenant, Guid operation, IReadOnlyList<Guid> registrations, CancellationToken ct) => throw new ExternalDependencyUnavailableException();
    public Task<EventParticipantContext> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct) =>
        throw new ExternalDependencyUnavailableException();
    public Task<bool> HasValidConfigurationAsync(Guid tenantId, Guid eventId, CancellationToken ct) => throw new ExternalDependencyUnavailableException();
}
public sealed class EventAccess(ICurrentActor actor, ICommunityAccessAuthorizer authorizer, IEventParticipantBoundary boundary)
{
    public void Manage(Guid tenant, bool read = false) => authorizer.EnsureTenantPermission(tenant,
        read ? CommunityPermissions.EVENT_READ : CommunityPermissions.EVENT_MANAGE);
    public bool CanReadManagement(Guid tenant)
    {
        try { Manage(tenant, true); return true; }
        catch (ForbiddenException) { return false; }
    }
    public async Task<EventParticipantContext> ResolveAsync(Guid tenant, CancellationToken ct)
    {
        if (!actor.IsAuthenticated || actor.AccountId is null) throw new UnauthenticatedException();
        if (tenant == Guid.Empty || actor.TenantId != tenant || actor.CompanyId is null ||
            !(actor.Role == "BUSINESS_OWNER" || (actor.Role is "CUSTOM" or "ASSOCIATION_ADMIN" &&
                actor.Permissions.Contains(CommunityPermissions.EVENT_REGISTER)))) throw new ForbiddenException();
        var context = await boundary.ResolveAsync(tenant, actor.AccountId.Value, actor.CompanyId.Value, ct);
        if (context is null || context.TenantId != tenant || context.AccountId != actor.AccountId || context.CompanyId != actor.CompanyId ||
            context.MembershipId == Guid.Empty || (context.MembershipActive && context.MembershipId is null)) throw new ExternalDependencyUnavailableException();
        if (!context.CompanyUsable) throw new ForbiddenException();
        return context;
    }
    public static void EnsureEligible(Event e, EventParticipantContext context)
    {
        if (e.TenantId != context.TenantId || !context.CompanyUsable ||
            (e.Visibility == ContentVisibility.MEMBERS_ONLY && (!context.MembershipActive || context.MembershipId is null))) throw new ForbiddenException();
    }
}
