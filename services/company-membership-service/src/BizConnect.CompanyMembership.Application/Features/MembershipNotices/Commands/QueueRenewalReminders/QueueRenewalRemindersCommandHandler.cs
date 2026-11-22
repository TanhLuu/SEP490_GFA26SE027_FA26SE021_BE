using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipNotices;
using BizConnect.CompanyMembership.Application.Features.MembershipReminders;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Application.Features.MembershipNotices.Commands.QueueRenewalReminders;
public sealed class QueueRenewalRemindersCommandHandler(IReminderScanStore store, TimeProvider clock) : IRequestHandler<QueueRenewalRemindersCommand, int>
{
    public async Task<int> Handle(QueueRenewalRemindersCommand request, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var policies = await store.PoliciesAsync(ct);
        var days = policies.Values.SelectMany(x => x).Concat(MembershipReminderActions.DefaultDaysBefore).ToArray();
        var horizon = now.AddDays(days.Max());
        var due = await store.MembersAsync(now, horizon, ct);
        var queued = 0;
        foreach (var member in due)
        {
            // Only the narrowest threshold reached is queued; a wider one that was missed is not back-filled.
            var configured = policies.GetValueOrDefault(member.TenantId) ?? MembershipReminderActions.DefaultDaysBefore;
            var reached = configured.Where(day => member.EndsAt!.Value - now <= TimeSpan.FromDays(day)).ToArray();
            if (reached.Length == 0)
                continue;
            var threshold = TimeSpan.FromDays(reached.Min());
            var fact = MembershipNotifications.RenewalReminder(member, threshold, now);
            queued += await store.InsertAsync(fact, now, ct);
        }

        return queued;
    }
}
