using BizConnect.CompanyMembership.Domain.Entities;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipReminders.Queries.ReminderGet;
public sealed class ReminderGetQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenants, MediatR.ISender mediator) : MembershipReminderContext(store, actor, clock, tenants, mediator), IRequestHandler<ReminderGetQuery, MembershipReminderView>
{
    public async Task<MembershipReminderView> Handle(ReminderGetQuery request, CancellationToken ct)
    {
        var tenantId = request.tenantId;
        await actor.AssociationAsync(tenantId, ct);
        var policy = await store.FindAsync<MembershipReminderPolicy>(x => x.TenantId == tenantId, ct);
        return policy is null ? new(DefaultDaysBefore, 0, true) : new(policy.DaysBefore.ToArray(), policy.Version, false);
    }
}
