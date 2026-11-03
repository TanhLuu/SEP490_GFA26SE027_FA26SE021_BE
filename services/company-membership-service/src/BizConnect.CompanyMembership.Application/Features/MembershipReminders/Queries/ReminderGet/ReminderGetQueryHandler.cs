using BizConnect.CompanyMembership.Domain.Entities;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipReminders;
namespace BizConnect.CompanyMembership.Application.Features.MembershipReminders.Queries.ReminderGet;
public sealed class ReminderGetQueryHandler(MembershipReminderActions actions, ICompanyDataStore store, IBusinessActor actor) : IRequestHandler<ReminderGetQuery, MembershipReminderView>
{
    public async Task<MembershipReminderView> Handle(ReminderGetQuery request, CancellationToken ct)
    {
        var tenantId = request.tenantId;
        await actor.AssociationAsync(tenantId, ct);
        var policy = await store.FindAsync<MembershipReminderPolicy>(x => x.TenantId == tenantId, ct);
        return policy is null ? new(MembershipReminderActions.DefaultDaysBefore, 0, true) : new(policy.DaysBefore.ToArray(), policy.Version, false);
    }
}
