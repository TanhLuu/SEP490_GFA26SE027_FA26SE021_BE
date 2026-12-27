using MediatR;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.SupportNotifications.Commands.DispatchSupportNotice;

public sealed class DispatchSupportNoticeCommandHandler(ISupportNoticeOutbox outbox, ISupportNoticeReader reader,
    ISupportNoticeRecipients recipients, IInAppNoticeSender sender, TimeProvider clock) : IRequestHandler<DispatchSupportNoticeCommand, bool>
{
    private const string TenantStatusChanged = "platform.tenant.status_changed.v1";
    private static readonly string[] EventTypes = [SupportRules.NoticeEvent, TenantStatusChanged, SubscriptionRenewalNotice.EventType, AssociationVerificationRules.NoticeEvent, PayoutAccountNotice.EventType, TenantChangeNotice.EventType, PaymentReviewNotice.EventType];
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public async Task<bool> Handle(DispatchSupportNoticeCommand request, CancellationToken ct)
    {
        if (!sender.IsConfigured())
            return false;
        var notice = await outbox.ClaimNextAsync(EventTypes, clock.GetUtcNow(), TimeSpan.FromSeconds(180), ct);
        if (notice is null)
            return false;
        string? error = null;
        try
        {
            if (notice.EventType == TenantStatusChanged)
                await SendTenantStatusAsync(notice, ct);
            else if (await ComposeAsync(notice, ct) is { } message)
                await sender.SendAsync(message, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            error = "SUPPORT_NOTIFICATION_UNAVAILABLE";
        }

        await outbox.CompleteAsync(notice, error, clock.GetUtcNow(), ct);
        return true;
    }

    /// <summary>The notification to send, or null when the notice is obsolete and is acknowledged silently.</summary>
    private async Task<InAppNotice?> ComposeAsync(ClaimedNotice notice, CancellationToken ct)
    {
        if (notice.EventType == SubscriptionRenewalNotice.EventType)
        {
            var fact = JsonSerializer.Deserialize<RenewalFact>(notice.Payload) ?? throw new InvalidOperationException();
            var current = await reader.SubscriptionAsync(fact.TenantId, fact.SubscriptionId, ct);
            var terms = await reader.SubscriptionsAsync(fact.TenantId, ct);
            var renewable = await reader.CanRenewAsync(fact.TenantId, ct);
            // Payment can complete between scheduling and delivery; obsolete reminders are acknowledged silently.
            if (!renewable || SubscriptionRenewalNotice.Days(current, terms, clock.GetUtcNow()) != fact.Days)
                return null;
            var ids = Checked(await recipients.ForTenantAsync(fact.TenantId, "AA", ct));
            return new(notice.EventId, SubscriptionRenewalNotice.Topic, fact.TenantId,
                fact.Days == 1 ? "Gói nền tảng sẽ hết hạn trong 24 giờ" : "Gói nền tảng sắp hết hạn",
                $"Kỳ gói kết thúc lúc {fact.EndsAt.ToOffset(TimeSpan.FromHours(7)):HH:mm 'ngày' dd/MM/yyyy}. Hãy gia hạn để tiếp tục sử dụng.",
                "PLATFORM_SUBSCRIPTION", fact.SubscriptionId, ids);
        }

        if (notice.EventType == AssociationVerificationRules.NoticeEvent)
        {
            var fact = JsonSerializer.Deserialize<LegalFact>(notice.Payload, Web) ?? throw new InvalidOperationException();
            if (fact.TenantId == Guid.Empty || fact.VerificationId == Guid.Empty || fact.Side is not ("AA" or "SA"))
                throw new InvalidOperationException();
            var tenant = await reader.TenantAsync(fact.TenantId, ct);
            var operating = tenant.Status is TenantStatus.ACTIVE or TenantStatus.SUSPENDED;
            // An association being set up has no association grants yet: tell its assigned administrator.
            var ids = Checked(fact.Side == "AA" && !operating
                ? await reader.AssignedAdministratorsAsync(fact.TenantId, ct)
                : await recipients.ForTenantAsync(fact.TenantId, fact.Side, ct));
            var (title, body) = (fact.Side, fact.Status) switch
            {
                ("SA", _) when fact.SelfSubmitted => ("Có giấy tờ hiệp hội tự bổ sung cần duyệt", $"{tenant.LegalName} đã gửi giấy tờ không bắt buộc tự bổ sung. Mở hàng đợi hồ sơ để xem và duyệt."),
                ("SA", _) => ("Có hồ sơ pháp lý hiệp hội cần duyệt", $"{tenant.LegalName} đã gửi hồ sơ pháp lý. Mở hàng đợi hồ sơ để xem và duyệt."),
                (_, "APPROVED") when fact.SelfSubmitted => ("Giấy tờ tự bổ sung đã được duyệt", "Giấy tờ mới đã được cập nhật vào hồ sơ pháp lý của hiệp hội."),
                (_, "REJECTED") when fact.SelfSubmitted => ("Giấy tờ tự bổ sung không được duyệt", "Mở Hồ sơ pháp lý để xem lý do. Hiệp hội không bị ảnh hưởng và có thể nộp lại."),
                (_, "NEED_MORE_INFO") when fact.SelfSubmitted => ("Giấy tờ tự bổ sung cần bổ sung thêm", "Mở Hồ sơ pháp lý để xem nội dung cần bổ sung và hạn nộp."),
                (_, "CANCELLED") when fact.SelfSubmitted && !string.IsNullOrWhiteSpace(fact.Note) => ("Hồ sơ tự bổ sung giấy tờ đã tự đóng", fact.Note),
                // Only the first dossier leads to choosing a package.
                (_, "APPROVED") when fact.Kind == nameof(AssociationVerificationKind.REVERIFICATION) => ("Hồ sơ xác minh lại đã được duyệt", "Giấy tờ hiệp hội nộp lại đã được nền tảng chấp nhận."),
                (_, "APPROVED") => ("Hồ sơ pháp lý đã được duyệt", "Hiệp hội đã được xác minh pháp lý. Bạn có thể tiếp tục chọn gói và thanh toán."),
                (_, "REJECTED") => ("Hồ sơ pháp lý bị từ chối", "Mở Hồ sơ pháp lý để xem lý do và nộp lại hồ sơ."),
                (_, "NEED_MORE_INFO") => ("Hồ sơ pháp lý cần bổ sung", "Quản trị nền tảng yêu cầu bổ sung giấy tờ. Mở Hồ sơ pháp lý để xem nội dung cần bổ sung."),
                (_, "CANCELLED") when !string.IsNullOrWhiteSpace(fact.Note) => ("Yêu cầu nộp giấy tờ đã đóng", fact.Note),
                (_, "CANCELLED") => ("Yêu cầu xác minh lại đã hủy", "Quản trị nền tảng đã hủy yêu cầu xác minh lại hồ sơ pháp lý."),
                _ => ("Yêu cầu xác minh lại hồ sơ pháp lý", "Quản trị nền tảng yêu cầu hiệp hội nộp lại giấy tờ. Mở Hồ sơ pháp lý để xem giấy tờ và hạn nộp." + (string.IsNullOrWhiteSpace(fact.Note) ? "" : " " + fact.Note))
            };
            return new(notice.EventId, "TENANT_STATUS_CHANGED", fact.Side == "AA" && operating ? fact.TenantId : null, title, body,
                "ASSOCIATION_VERIFICATION", fact.Side == "SA" ? fact.TenantId : fact.VerificationId, ids);
        }

        if (notice.EventType == PayoutAccountNotice.EventType)
        {
            var fact = JsonSerializer.Deserialize<PayoutAccountNotice.Fact>(notice.Payload, Web) ?? throw new InvalidOperationException();
            if (!PayoutAccountNotice.Valid(fact))
                throw new InvalidOperationException();
            var account = PayoutAccountNotice.Account(fact);
            if (fact.Action == "SUBMITTED")
            {
                var tenant = await reader.TenantAsync(fact.TenantId, ct);
                return new(notice.EventId, "TENANT_STATUS_CHANGED", null, "Có tài khoản nhận tiền cần duyệt",
                    $"{tenant.LegalName} gửi tài khoản nhận tiền {account}. Mở hàng đợi để đối chiếu với PayOS và duyệt.",
                    PayoutAccountNotice.ObjectType, fact.PayoutAccountId, Checked(await recipients.ForTenantAsync(fact.TenantId, "SA", ct)));
            }
            var (title, body) = fact.Action switch
            {
                "APPROVED" => ("Tài khoản nhận tiền đã được duyệt", $"Tài khoản {account} bắt đầu nhận phí hội viên và phí sự kiện."),
                "LOCKED" => ("Tài khoản nhận tiền bị tạm khóa", $"Quản trị nền tảng đã tạm khóa tài khoản {account}. Doanh nghiệp chưa thể thanh toán mới; liên hệ BizConnect để được hỗ trợ."),
                "UNLOCKED" => ("Tài khoản nhận tiền đã được mở khóa", $"Tài khoản {account} nhận thanh toán trở lại."),
                _ => ("Tài khoản nhận tiền bị từ chối", $"BizConnect từ chối tài khoản {account}. Mở Tài khoản nhận tiền để xem lý do và gửi lại.")
            };
            return new(notice.EventId, "TENANT_STATUS_CHANGED", fact.TenantId, title, body,
                PayoutAccountNotice.ObjectType, fact.PayoutAccountId, Checked(await recipients.ForTenantAsync(fact.TenantId, "AA", ct)));
        }

        if (notice.EventType == TenantChangeNotice.EventType)
        {
            var fact = JsonSerializer.Deserialize<TenantChangeNotice.Fact>(notice.Payload, Web) ?? throw new InvalidOperationException();
            if (!TenantChangeNotice.Valid(fact))
                throw new InvalidOperationException();
            var tenant = await reader.TenantAsync(fact.TenantId, ct);
            // Both sides open the association (objectId = tenant): the platform its change tab, the association its verified info.
            if (fact.Status == nameof(TenantChangeRequestStatus.SUBMITTED))
                return new(notice.EventId, "TENANT_STATUS_CHANGED", null, "Có yêu cầu thay đổi thông tin hiệp hội cần duyệt",
                    $"{tenant.LegalName} đã gửi yêu cầu thay đổi thông tin đã xác minh. Mở hiệp hội để xem và duyệt.",
                    TenantChangeNotice.ObjectType, fact.TenantId, Checked(await recipients.ForTenantAsync(fact.TenantId, "SA", ct)));
            var (title, body) = fact.Status switch
            {
                nameof(TenantChangeRequestStatus.APPROVED) => ("Yêu cầu thay đổi thông tin đã được duyệt", "Thông tin đã xác minh của hiệp hội đã được cập nhật theo yêu cầu."),
                nameof(TenantChangeRequestStatus.REJECTED) => ("Yêu cầu thay đổi thông tin bị từ chối", "Mở Thông tin đã xác minh để xem lý do."),
                _ => ("Yêu cầu thay đổi thông tin cần bổ sung", "Quản trị nền tảng yêu cầu bổ sung. Mở Thông tin đã xác minh để xem nội dung và gửi lại.")
            };
            return new(notice.EventId, "TENANT_STATUS_CHANGED", fact.TenantId, title, body,
                TenantChangeNotice.ObjectType, fact.TenantId, Checked(await recipients.ForTenantAsync(fact.TenantId, "AA", ct)));
        }

        if (notice.EventType == PaymentReviewNotice.EventType)
        {
            var fact = JsonSerializer.Deserialize<PaymentReviewNotice.Fact>(notice.Payload, Web) ?? throw new InvalidOperationException();
            var tenant = await reader.TenantAsync(fact.TenantId, ct);
            return new(notice.EventId, "TENANT_STATUS_CHANGED", null, "Có khoản thanh toán gói cần đối soát",
                $"Đã nhận tiền gói nền tảng của {tenant.LegalName} nhưng chưa ghi được vào gói. Mở hiệp hội để xử lý.",
                "TENANT", fact.TenantId, Checked(await recipients.ForTenantAsync(fact.TenantId, "SA", ct)));
        }

        var support = JsonSerializer.Deserialize<SupportFact>(notice.Payload) ?? throw new InvalidOperationException();
        Guid[] supportIds;
        if (support.CompanyId is not null && support.Side is "AA" or "BUSINESS")
            supportIds = [support.RequesterAccountId ?? throw new InvalidOperationException()]; // The business owner who asked.
        else
        {
            // The service token is bound to the subject: the association, or the requesting company for platform recipients.
            var side = support.Side == "AA_RECEIVER" ? "AA" : support.Side;
            supportIds = (support.RecipientTenantId ?? support.TenantId) is { } tenant
                ? await recipients.ForTenantAsync(tenant, side, ct)
                : await recipients.ForCompanyAsync(support.CompanyId ?? throw new InvalidOperationException(), side, ct);
        }

        Checked(supportIds);
        var kind = await reader.MessageKindAsync(support.RequestId, support.MessageId, ct);
        return new(notice.EventId, "SUPPORT_UPDATED", support.RecipientTenantId ?? support.TenantId,
            kind switch
            {
                SupportMessageKind.CREATED => "Có yêu cầu hỗ trợ mới",
                SupportMessageKind.RESOLVE => "Yêu cầu hỗ trợ đã được giải quyết",
                _ => "Yêu cầu hỗ trợ có cập nhật"
            },
            "Mở yêu cầu hỗ trợ để xem nội dung và phản hồi.",
            support.Side == "AA_RECEIVER" ? "ASSOCIATION_SUPPORT_REQUEST" : "SUPPORT_REQUEST", support.RequestId, supportIds);
    }

    /// <summary>Tells the administrators why the status changed, then the member companies what it means for them. Each
    /// message keeps its own stable ID, so a retry never repeats one already delivered.</summary>
    private async Task SendTenantStatusAsync(ClaimedNotice notice, CancellationToken ct)
    {
        var fact = JsonSerializer.Deserialize<TenantFact>(notice.Payload, Web) ?? throw new InvalidOperationException();
        if (fact.TenantId == Guid.Empty || fact.Status is not ("ACTIVE" or "SUSPENDED" or "CLOSED") || string.IsNullOrWhiteSpace(fact.Reason))
            throw new InvalidOperationException();
        // Closing takes the grant away and reopening may still be giving it back: those notices go to the assigned
        // account and are not bound to the association.
        var granted = fact.Status != "CLOSED" && fact.PreviousStatus != "CLOSED";
        var administrators = granted ? await recipients.ForTenantAsync(fact.TenantId, "AA", ct) : await reader.AssignedAdministratorsAsync(fact.TenantId, ct);
        var (title, next) = (fact.Status, fact.PreviousStatus) switch
        {
            ("CLOSED", _) => ("Hiệp hội đã đóng", "Quyền quản trị đã được thu hồi; dữ liệu vẫn được giữ lại."),
            ("SUSPENDED", "CLOSED") => ("Hiệp hội đã được mở lại", "Hiệp hội đang tạm đình chỉ và chờ nền tảng khôi phục hoạt động."),
            ("SUSPENDED", "SUSPENDED") => ("Hiệp hội tiếp tục tạm đình chỉ", "Nền tảng sẽ khôi phục thủ công; hồ sơ được duyệt không tự mở lại hoạt động."),
            ("SUSPENDED", _) => ("Hiệp hội đang tạm đình chỉ", "Trong thời gian này chỉ nộp hồ sơ pháp lý, gia hạn gói, hủy sự kiện, ghi nhận hoàn phí và điểm danh thủ công."),
            _ => ("Hiệp hội được khôi phục hoạt động", "Mở trang hiệp hội để tiếp tục làm việc.")
        };
        foreach (var page in administrators.Distinct().Chunk(1000))
            await sender.SendAsync(new(notice.EventId, "TENANT_STATUS_CHANGED", granted ? fact.TenantId : null, title, $"Lý do: {fact.Reason.TrimEnd('.')}. {next}", "TENANT", fact.TenantId, page), ct);

        if (fact.PreviousStatus is not null)
            return; // Members already know the association is not operating.
        var name = (await reader.TenantAsync(fact.TenantId, ct)).LegalName;
        var (memberTitle, memberBody) = fact.Status switch
        {
            "CLOSED" => ("Hiệp hội đã đóng", $"{name} đã ngừng hoạt động trên BizConnect."),
            "SUSPENDED" => ("Hiệp hội đang tạm đình chỉ", $"{name} đang tạm đình chỉ. Các cuộc bỏ phiếu đang mở bị hủy và không có kết quả; đăng ký và thanh toán mới tạm dừng."),
            _ => ("Hiệp hội hoạt động trở lại", $"{name} đã hoạt động trở lại.")
        };
        for (Guid? after = null; ;)
        {
            var members = await recipients.MemberOwnersAsync(fact.TenantId, after, ct);
            foreach (var page in members.AccountIds.Distinct().Order().Chunk(1000))
                await sender.SendAsync(new(PageId(notice.EventId, page), "TENANT_STATUS_CHANGED", fact.TenantId, memberTitle, memberBody, "TENANT", fact.TenantId, page), ct);
            if (members.NextAfter is null)
                return;
            after = members.NextAfter;
        }
    }

    private static Guid PageId(Guid eventId, IEnumerable<Guid> accounts) => new(System.Security.Cryptography.SHA256.HashData(accounts.Prepend(eventId).SelectMany(x => x.ToByteArray()).ToArray()).AsSpan(0, 16));

    private static Guid[] Checked(Guid[] ids) => ids.Length is < 1 or > 1000 ? throw new InvalidOperationException() : ids;

    private sealed record RenewalFact(Guid TenantId, Guid SubscriptionId, DateTimeOffset EndsAt, int Days);
    private sealed record TenantFact(Guid TenantId, string Status, string Reason, string? PreviousStatus = null);
    private sealed record LegalFact(Guid TenantId, Guid VerificationId, string Status, string Kind, string Side, string? Note = null, bool SelfSubmitted = false);
    private sealed record SupportFact(Guid? TenantId, Guid RequestId, Guid MessageId, string Side, Guid? CompanyId = null,
        Guid? RecipientTenantId = null, Guid? RequesterAccountId = null);
}
