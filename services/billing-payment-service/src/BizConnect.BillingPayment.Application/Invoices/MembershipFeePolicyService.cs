using BizConnect.BillingPayment.Application.Configuration;
using static BizConnect.BillingPayment.Application.Configuration.BillingActor;

namespace BizConnect.BillingPayment.Application.Invoices;

public sealed record MembershipFeePolicyResult(bool FeeRequired, Guid? ChargeRuleId, DateTimeOffset EvaluatedAt);

// A read-only policy decision, never an invoice snapshot or financial administration API.
public sealed class MembershipFeePolicyService(IInvoiceStore store, BillingServiceActor actor, TimeProvider clock)
{
    public const string ReadScope = "billing.membership-fee.policy.read";

    public async Task<MembershipFeePolicyResult> ResolveAsync(Guid tenantId, Guid membershipPackageId, CancellationToken ct)
    {
        actor.MembershipCaller(tenantId, ReadScope);
        Require(membershipPackageId != Guid.Empty, 400, "INVALID_MEMBERSHIP_PACKAGE_ID");
        var now = clock.GetUtcNow().ToUniversalTime();
        // Reuse the invoice resolver's ACTIVE Membership Fee query and [from,to) semantics.
        // Approval and later invoice creation are separate observations; invoice creation re-resolves price.
        var rules = await store.EffectiveMembershipRulesAsync(tenantId, membershipPackageId, now, ct);
        Require(rules.Count <= 1, 409, "AMBIGUOUS_MEMBERSHIP_CHARGE_RULE");
        return new(rules.Count == 1, rules.SingleOrDefault()?.ChargeRuleId, now);
    }
}
