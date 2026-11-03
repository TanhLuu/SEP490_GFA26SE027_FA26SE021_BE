using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipNotices;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Application.Features.MembershipNotices.Commands.QueueVerificationReminders;
public sealed class QueueVerificationRemindersCommandHandler(IReminderScanStore store, TimeProvider clock) : IRequestHandler<QueueVerificationRemindersCommand, int>
{
    public async Task<int> Handle(QueueVerificationRemindersCommand request, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var horizon = now + TimeSpan.FromDays(3);
        var due = await store.VerificationsAsync(now, horizon, ct);
        var queued = 0;
        foreach (var item in due)
        {
            var fact = MembershipNotifications.Verification(item, "DUE_SOON", now, $"verification-due:{item.CaseId:D}:{item.DueAt!.Value.UtcTicks}");
            queued += await store.InsertAsync(fact, now, ct);
        }

        return queued;
    }
}
