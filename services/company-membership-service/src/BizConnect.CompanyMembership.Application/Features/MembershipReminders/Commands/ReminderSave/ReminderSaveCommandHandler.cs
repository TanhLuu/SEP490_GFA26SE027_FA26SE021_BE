using BizConnect.CompanyMembership.Domain.Entities;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipReminders;
namespace BizConnect.CompanyMembership.Application.Features.MembershipReminders.Commands.ReminderSave;
public sealed class ReminderSaveCommandHandler(MembershipReminderActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenants) : IRequestHandler<ReminderSaveCommand, MembershipReminderView>
{
    public async Task<MembershipReminderView> Handle(ReminderSaveCommand request, CancellationToken ct)
    {
        var tenantId = request.tenantId;
        var input = request.input;
        await actor.AssociationAsync(tenantId, ct);
        var days = MembershipReminderActions.ValidateDays(input.DaysBefore);
        await MembershipRules.TenantAsync(tenants, tenantId, ct);
        return await store.SerializedAsync(tenantId, async () =>
        {
            var policy = await store.FindAsync<MembershipReminderPolicy>(x => x.TenantId == tenantId, ct);
            Rules.Version(policy?.Version ?? 0, input.Version);
            if (policy is null)
            {
                policy = new()
                {
                    TenantId = tenantId,
                    Version = 1
                };
                store.Add(policy);
            }
            else
                store.Touch(policy);
            policy.DaysBefore = days;
            policy.UpdatedAt = clock.GetUtcNow();
            policy.UpdatedByAccountId = actor.AccountId;
            await store.SaveAsync(ct);
            return new MembershipReminderView(policy.DaysBefore.ToArray(), policy.Version, false);
        }, ct);
    }
}
