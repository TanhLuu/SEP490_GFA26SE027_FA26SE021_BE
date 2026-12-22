using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Exceptions;

namespace BizConnect.CommunityEvent.Application.Features.AssociationObligations;
/// <summary>The Super Admin acts for an association that does not, and only while it is suspended.</summary>
internal static class AssociationObligationRules
{
    /// <summary>Billing answers at most this many registrations per lookup.</summary>
    private const int LookupBatch = 500;

    public static async Task<Guid> RequirePlatformAsync(ICurrentActor actor, ICommunityPackagePolicy tenants, Guid tenant, CancellationToken ct)
    {
        if (!actor.IsAuthenticated || actor.AccountId is not { } account)
            throw new UnauthenticatedException();
        if (actor.Role != "SUPER_ADMIN" || actor.Scope != "PLATFORM" || tenant == Guid.Empty)
            throw new ForbiddenException();
        if (await tenants.TenantStatusAsync(tenant, ct) != "SUSPENDED")
            throw new EventStateException("The association is not suspended.", "TENANT_NOT_SUSPENDED");
        return account;
    }

    /// <summary>Stored with the change, so the association and the companies later see why the platform stepped in.</summary>
    public static string Reason(string? value)
    {
        var reason = value?.Trim() ?? "";
        if (reason.Length is < 5 or > 300 || reason.Any(char.IsControl))
            throw new InputValidationException("PLATFORM_REASON_INVALID", "reason");
        return reason;
    }

    /// <summary>Collected fees of cancelled events whose refund is not recorded, by registration.</summary>
    public static async Task<IReadOnlyDictionary<Guid, EventFeePayment>> MissingRefundsAsync(IEventFeeRefunds refunds, Guid tenant, IReadOnlyList<CancelledFeeRow> fees, CancellationToken ct)
    {
        var missing = new Dictionary<Guid, EventFeePayment>();
        foreach (var batch in fees.Select(f => f.RegistrationId).Chunk(LookupBatch))
            foreach (var payment in await refunds.PaymentsAsync(tenant, batch, ct))
                if (payment is { PaidAmount: > 0, Refund: null })
                    missing[payment.RegistrationId] = payment;
        return missing;
    }
}
