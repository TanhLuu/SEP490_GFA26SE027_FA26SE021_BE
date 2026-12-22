using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetTenantLifecycle;
public sealed class GetTenantLifecycleQueryHandler(ITenantOperationsReader reader, ITenantLifecycleFacts facts, IUnappliedPayments payments, TimeProvider clock)
    : IRequestHandler<GetTenantLifecycleQuery, TenantLifecycleView>
{
    public async Task<TenantLifecycleView> Handle(GetTenantLifecycleQuery request, CancellationToken ct)
    {
        var id = request.TenantId;
        var tenant = await reader.TenantAsync(id, ct) ?? throw new NotFoundException("Tenant was not found.");
        var subscriptions = await reader.SubscriptionsAsync(id, ct);
        var dossier = await reader.OpenDossierAsync(id, ct);
        var suspendedByDossier = tenant.Status == TenantStatus.SUSPENDED && (await reader.OwnedSuspensionsAsync(id, ct)).Length > 0;
        var suspendedAt = await reader.SuspendedAtAsync(id, ct);
        var unapplied = await payments.ListAsync(id, ct);
        var owner = await reader.OwnerAsync(id, ct);
        var unavailable = new List<string>();

        AssociationAdministratorState? administrator = null;
        if (owner is { } account && account != Guid.Empty && tenant.ActivatedAt is not null)
            try
            {
                administrator = await facts.AdministratorAsync(id, account, ct);
            }
            catch (ServiceUnavailableException)
            {
                unavailable.Add("IAM");
            }

        var blockers = new List<TenantLifecycleItem>();
        var warnings = new List<TenantLifecycleItem>();
        if (tenant.ActivatedAt is not null && tenant.Status is TenantStatus.ACTIVE or TenantStatus.SUSPENDED or TenantStatus.CLOSING)
        {
            var community = facts.CommunityAsync(id, ct);
            var billing = facts.BillingAsync(id, ct);
            var members = facts.ActiveMembersAsync(id, ct);
            await Task.WhenAll(community, billing, members);
            if (await community is null)
                unavailable.Add("COMMUNITY");
            if (await billing is null)
                unavailable.Add("BILLING");
            if (await members is null)
                unavailable.Add("COMPANY");
            blockers.AddRange(TenantClosingCheck.Blockers(await community, await billing));
            blockers.AddRange(TenantClosingCheck.PlatformBlockers(subscriptions, unapplied.Count));

            if (await members is { } count && count > 0)
                warnings.Add(new("ACTIVE_MEMBERS", count, $"{count} doanh nghiệp hội viên đang hoạt động."));
            if (await community is { } activity)
            {
                if (activity.OpenVotes > 0)
                    warnings.Add(new("OPEN_VOTES", activity.OpenVotes, $"{activity.OpenVotes} cuộc bỏ phiếu đang mở sẽ bị hủy, không có kết quả và không thể khôi phục, kể cả khi khôi phục hiệp hội ngay sau đó."));
                if (activity.UpcomingEvents > 0)
                    warnings.Add(new("UPCOMING_EVENTS", activity.UpcomingEvents, $"{activity.UpcomingEvents} sự kiện sắp diễn ra."));
            }

            var end = subscriptions.Where(x => x.EndsAt > clock.GetUtcNow() && (x.Status == TenantSubscriptionStatus.ACTIVE
                || x.Status == TenantSubscriptionStatus.PENDING_PAYMENT && x.BillingInvoiceId is not null)).Select(x => (DateTimeOffset?)x.EndsAt).Max();
            if (end is { } until)
                warnings.Add(new("REMAINING_SUBSCRIPTION", 1, $"Gói nền tảng đã trả còn hạn đến {until.ToOffset(TimeSpan.FromHours(7)):dd/MM/yyyy}; thời hạn vẫn tính khi đình chỉ hoặc đóng."));
            if (dossier is not null)
                warnings.Add(new("OPEN_DOSSIER", 1, "Có hồ sơ pháp lý chưa xử lý xong."));
        }

        return new(id, tenant.Status, tenant.Version, suspendedByDossier, suspendedAt, tenant.IsSetupCancelled(), administrator, blockers, warnings, unapplied, unavailable);
    }
}
