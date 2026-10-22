using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Business;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record MembershipReminderInput([Required] int[]? DaysBefore, [Required, Range(0, long.MaxValue)] long? Version);
public sealed record MembershipReminderView(int[] DaysBefore, long Version, bool IsDefault);

public sealed class MembershipReminderService(ICompanyStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenants)
{
    public static int[] DefaultDaysBefore => [7, 1];
    public static int[] ValidateDays(int[]? days)
    {
        Rules.Require(days is { Length: <= 6 } && days.All(day => day is >= 1 and <= 60) &&
            days.Distinct().Count() == days.Length, 400, "INVALID_MEMBERSHIP_REMINDER_DAYS");
        return days!.OrderDescending().ToArray();
    }
    public async Task<MembershipReminderView> GetAsync(Guid tenantId, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        var policy = await store.FindAsync<MembershipReminderPolicy>(x => x.TenantId == tenantId, ct);
        return policy is null ? new(DefaultDaysBefore, 0, true) : new(policy.DaysBefore.ToArray(), policy.Version, false);
    }
    public async Task<MembershipReminderView> SaveAsync(Guid tenantId, MembershipReminderInput input, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        var days = ValidateDays(input.DaysBefore);
        await MembershipRules.TenantAsync(tenants, tenantId, ct);
        return await store.SerializedAsync(tenantId, async () =>
        {
            var policy = await store.FindAsync<MembershipReminderPolicy>(x => x.TenantId == tenantId, ct);
            Rules.Version(policy?.Version ?? 0, input.Version);
            if (policy is null)
            {
                policy = new() { TenantId = tenantId, Version = 1 };
                store.Add(policy);
            }
            else store.Touch(policy);
            policy.DaysBefore = days; policy.UpdatedAt = clock.GetUtcNow(); policy.UpdatedByAccountId = actor.AccountId;
            await store.SaveAsync(ct);
            return new MembershipReminderView(policy.DaysBefore.ToArray(), policy.Version, false);
        }, ct);
    }
}
