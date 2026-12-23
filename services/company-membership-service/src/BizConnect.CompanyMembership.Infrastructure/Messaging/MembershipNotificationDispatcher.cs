using System.Text.Json;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using BizConnect.Tenancy;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.MembershipNotices.Commands.DispatchMembershipOutbox;
using BizConnect.CompanyMembership.Application.Features.MembershipNotices.Commands.QueueRenewalReminders;
using BizConnect.CompanyMembership.Application.Features.MembershipNotices.Commands.QueueVerificationReminders;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Application.Features.MembershipReminders;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using MediatR;
namespace BizConnect.CompanyMembership.Infrastructure.Messaging;
/// <summary>
/// Delivers committed membership facts to Notification for Business Owners or association admins. One short claim
/// transaction per message; no database transaction is held over the HTTP call. Notification deduplicates by
/// the outbox EventId, so a retry after an uncertain response never creates a second notification.
/// </summary>
public sealed class MembershipNotificationDispatcher(CompanyMembershipDbContext db, ICompanyOwnerLookup owners, IMembershipNotificationSender sender, TimeProvider clock, IRegistrationApplicantLookup applicants) : IMembershipOutboxPublisher
{
    /// <summary>Longer than the slowest message: in-app notice 15 s, IAM lookup 10 s, one email 45 s.</summary>
    private static readonly TimeSpan Lease = TimeSpan.FromSeconds(120);

    public async Task<bool> DispatchOneAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var types = MembershipNotifications.EventTypes;
        OutboxMessage? message;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            message = await db.OutboxMessages.FromSqlInterpolated($"""
                SELECT * FROM public."OutboxMessage" WHERE event_type = ANY({types})
                AND (status = 'PENDING' OR (status = 'FAILED' AND next_attempt_at <= {now}))
                AND (lease_until IS NULL OR lease_until <= {now})
                ORDER BY occurred_at, event_id LIMIT 1 FOR UPDATE SKIP LOCKED
                """).SingleOrDefaultAsync(ct);
            if (message is null)
                return false;
            message.ClaimToken = Guid.NewGuid();
            message.LeaseUntil = now + Lease;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        var claim = message.ClaimToken;
        string? error = null;
        var terminal = false;
        try
        {
            // Membership facts belong to one association (tenantId in the payload); company status facts are platform-wide.
            using (TenantData.ForMessage(message.Payload))
                await DeliverAsync(message, ct);
        }
        catch (OperationCanceledException)when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (BusinessException failure)
        {
            error = failure.Code;
            terminal = failure.Status == 400;
        }
        catch (JsonException)
        {
            error = "INVALID_MEMBERSHIP_NOTIFICATION_FACT";
            terminal = true;
        }
        catch (NotificationBrokerUnavailableException)
        {
            error = "NOTIFICATION_BROKER_UNAVAILABLE";
        }
        catch (Exception)
        {
            error = "MEMBERSHIP_NOTIFICATION_FAILED";
        }

        var doneAt = clock.GetUtcNow();
        var rows = db.OutboxMessages.Where(x => x.EventId == message.EventId && x.ClaimToken == claim && x.LeaseUntil > doneAt);
        if (error is null)
            await rows.ExecuteUpdateAsync(set => set.SetProperty(x => x.Status, OutboxStatus.PUBLISHED).SetProperty(x => x.PublishedAt, doneAt).SetProperty(x => x.LastError, (string? )null).SetProperty(x => x.NextAttemptAt, (DateTimeOffset? )null).SetProperty(x => x.ClaimToken, (Guid? )null).SetProperty(x => x.LeaseUntil, (DateTimeOffset? )null), ct);
        else
        {
            // Bounded backoff: after 10 failures the fact stays FAILED for operator inspection.
            DateTimeOffset? next = terminal || message.RetryCount >= 9 && error != "NOTIFICATION_BROKER_UNAVAILABLE" ? null : doneAt.AddSeconds(Math.Min(900, 5 * Math.Pow(2, Math.Min(message.RetryCount, 8))));
            await rows.ExecuteUpdateAsync(set => set.SetProperty(x => x.Status, OutboxStatus.FAILED).SetProperty(x => x.RetryCount, x => x.RetryCount + 1).SetProperty(x => x.LastError, error).SetProperty(x => x.NextAttemptAt, next).SetProperty(x => x.ClaimToken, (Guid? )null).SetProperty(x => x.LeaseUntil, (DateTimeOffset? )null), ct);
        }

        db.ChangeTracker.Clear();
        return true;
    }

    private sealed record Fact(Guid? MembershipId, Guid? ApplicationId, Guid TenantId, Guid CompanyId, DateTimeOffset? EndsAt, string? Action, string? Reason, string? Status);
    private sealed record CompanyFact(Guid CompanyId, string Status, string? Reason);
    /// <summary>Platform-level notice (no tenant). Recipients are the accounts whose company registration the platform
    /// approved, i.e. the owners it granted; IAM owner lookup is tenant-scoped and a company may belong to none.</summary>
    private async Task DeliverCompanyStatusAsync(OutboxMessage message, CancellationToken ct)
    {
        var fact = JsonSerializer.Deserialize<CompanyFact>(message.Payload, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (fact is null || fact.CompanyId == Guid.Empty)
            throw new BusinessException(400, "INVALID_MEMBERSHIP_NOTIFICATION_FACT");
        var company = await db.Companies.AsNoTracking().SingleOrDefaultAsync(x => x.CompanyId == fact.CompanyId, ct) ?? throw new BusinessException(400, "INVALID_MEMBERSHIP_NOTIFICATION_FACT");
        var(title, body) = fact.Status switch
        {
            "SUSPENDED" => ("Doanh nghiệp bị đình chỉ hoạt động", $"Quản trị nền tảng đã đình chỉ hoạt động của {company.DisplayName}. Bạn vẫn xem được hồ sơ, hội viên và hóa đơn nhưng chưa thể thực hiện các hoạt động nghiệp vụ."),
            "ACTIVE" => ("Doanh nghiệp được khôi phục hoạt động", $"Quản trị nền tảng đã khôi phục hoạt động của {company.DisplayName}. Gói đã thanh toán trong thời gian đình chỉ được kích hoạt."),
            _ => throw new BusinessException(400, "INVALID_MEMBERSHIP_NOTIFICATION_FACT")};
        if (!string.IsNullOrWhiteSpace(fact.Reason))
            body += $" Lý do: {Clip(fact.Reason, 500)}";
        body = Clip(new string (body.Select(c => char.IsControl(c) && c != '\n' ? ' ' : c).ToArray()), 1999);
        var recipients = await db.BusinessRegistrations.AsNoTracking().Where(x => x.CompanyId == company.CompanyId && x.Status == BusinessRegistrationStatus.APPROVED).Select(x => x.ApplicantAccountId).Distinct().ToArrayAsync(ct);
        if (recipients.Length == 0)
            return; // Imported companies without an approved owner have nobody to tell.
        await sender.SendInAppAsync(new InAppNotice(message.EventId, "COMPANY_STATUS_CHANGED", null, title, body, "COMPANY", company.CompanyId, recipients), ct);
    }

    private sealed record VerificationFact(Guid CaseId, Guid CompanyId, string Kind, string Action, string? Reason, DateTimeOffset? DueAt);
    /// <summary>A verification case needs the owner or was decided: told to the company's approved owners (platform-level).</summary>
    private async Task DeliverVerificationAsync(OutboxMessage message, CancellationToken ct)
    {
        var fact = JsonSerializer.Deserialize<VerificationFact>(message.Payload, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (fact is null || fact.CaseId == Guid.Empty || fact.CompanyId == Guid.Empty)
            throw new BusinessException(400, "INVALID_MEMBERSHIP_NOTIFICATION_FACT");
        var company = await db.Companies.AsNoTracking().SingleOrDefaultAsync(x => x.CompanyId == fact.CompanyId, ct) ?? throw new BusinessException(400, "INVALID_MEMBERSHIP_NOTIFICATION_FACT");
        var recipients = await db.BusinessRegistrations.AsNoTracking().Where(x => x.CompanyId == company.CompanyId && x.Status == BusinessRegistrationStatus.APPROVED).Select(x => x.ApplicantAccountId).Distinct().ToArrayAsync(ct);
        if (recipients.Length == 0)
            return;
        var change = fact.Kind == nameof(VerificationCaseKind.CHANGE_REQUEST);
        // Optional documents the owner added on their own: the platform never asked for them.
        var self = !change && await db.CompanyVerificationCases.AsNoTracking().AnyAsync(x => x.CaseId == fact.CaseId && x.Severity == VerificationSeverity.NOTICE && recipients.Contains(x.OpenedByAccountId), ct);
        var dossier = change ? "yêu cầu thay đổi thông tin" : self ? "giấy tờ tự bổ sung" : "hồ sơ xác minh lại";
        var due = fact.DueAt is { } at ? $" Hạn nộp: {MembershipNotifications.Display(at)}." : "";
        var(title, body) = fact.Action switch
        {
            "REQUESTED" => ("Yêu cầu xác minh lại hồ sơ doanh nghiệp", $"Quản trị nền tảng yêu cầu {company.DisplayName} nộp lại giấy tờ để xác minh.{due}"),
            "MORE_INFO" => ("Hồ sơ cần bổ sung", $"Quản trị nền tảng yêu cầu bổ sung {dossier} của {company.DisplayName}.{(change ? "" : due)}"),
            "DUE_SOON" => ("Sắp hết hạn nộp hồ sơ xác minh", self ? $"Giấy tờ tự bổ sung của {company.DisplayName} chưa được gửi duyệt. Quá hạn, hồ sơ tự đóng và doanh nghiệp không bị ảnh hưởng.{due}" : $"Hồ sơ xác minh lại của {company.DisplayName} chưa được nộp.{due}"),
            "APPROVED" => (change ? "Yêu cầu thay đổi thông tin đã được duyệt" : self ? "Giấy tờ tự bổ sung đã được duyệt" : "Hồ sơ xác minh lại đã được chấp nhận", change ? $"Thông tin mới của {company.DisplayName} đã được cập nhật." : self ? $"Giấy tờ mới của {company.DisplayName} đã được cập nhật vào hồ sơ." : $"Hồ sơ xác minh lại của {company.DisplayName} đã được chấp nhận."),
            "REJECTED" => (change ? "Yêu cầu thay đổi thông tin không được duyệt" : self ? "Giấy tờ tự bổ sung không được duyệt" : "Hồ sơ xác minh lại không được chấp nhận", $"Quản trị nền tảng đã từ chối {dossier} của {company.DisplayName}.{(self ? " Doanh nghiệp không bị ảnh hưởng và có thể nộp lại." : "")}"),
            "CANCELLED" => ("Yêu cầu xác minh lại đã được rút", $"Quản trị nền tảng đã rút yêu cầu xác minh lại đối với {company.DisplayName}."),
            "EXPIRED" => self ? ("Hồ sơ tự bổ sung giấy tờ đã tự đóng", $"Hồ sơ tự bổ sung giấy tờ của {company.DisplayName} đã được đóng.") : ("Yêu cầu bổ sung giấy tờ đã tự đóng", $"Yêu cầu bổ sung giấy tờ của {company.DisplayName} đã được đóng."),
            _ => throw new BusinessException(400, "INVALID_MEMBERSHIP_NOTIFICATION_FACT")};
        if (!string.IsNullOrWhiteSpace(fact.Reason) && fact.Action is not "DUE_SOON")
            body += $" Nội dung: {Clip(fact.Reason, 500)}";
        body = Clip(new string (body.Select(c => char.IsControl(c) && c != '\n' ? ' ' : c).ToArray()), 1999);
        await sender.SendInAppAsync(new InAppNotice(message.EventId, "COMPANY_VERIFICATION_UPDATED", null, title, body, "COMPANY_VERIFICATION", fact.CaseId, recipients), ct);
    }

    private sealed record RegistrationFact(Guid RegistrationId, Guid CompanyId, Guid ApplicantAccountId, BusinessRegistrationStatus Status, string? Reason);
    /// <summary>The result of a registration review, told to its applicant by e-mail: an account that is not approved yet
    /// has no notification inbox and no push. An approval is also kept in the inbox the applicant is about to get.</summary>
    private async Task DeliverRegistrationAsync(OutboxMessage message, CancellationToken ct)
    {
        var fact = JsonSerializer.Deserialize<RegistrationFact>(message.Payload, RegistrationJson);
        if (fact is null || fact.RegistrationId == Guid.Empty || fact.ApplicantAccountId == Guid.Empty)
            throw new BusinessException(400, "INVALID_MEMBERSHIP_NOTIFICATION_FACT");
        var company = await db.Companies.AsNoTracking().SingleOrDefaultAsync(x => x.CompanyId == fact.CompanyId, ct) ?? throw new BusinessException(400, "INVALID_MEMBERSHIP_NOTIFICATION_FACT");
        if (fact.Status == BusinessRegistrationStatus.APPROVED)
            await sender.SendInAppAsync(new InAppNotice(message.EventId, "BUSINESS_REGISTRATION_DECIDED", null, "Hồ sơ doanh nghiệp đã được duyệt", Clip($"Hồ sơ của {company.DisplayName} đã được duyệt. Bạn có thể tìm và xin gia nhập hiệp hội.", 1999), "BUSINESS_REGISTRATION", fact.RegistrationId, [fact.ApplicantAccountId]), ct);
        if (await applicants.FindAsync(fact.ApplicantAccountId, ct) is not { } applicant)
            return;
        // A new request id is used only after the previous one failed, or stayed without a result for minutes because
        // Notification stopped. A call whose answer was lost is asked again under the same id, and Notification returns
        // its result instead of sending twice. One round sends at most one new email; the next one waits for the backoff.
        for (var attempt = 0; attempt <= message.RetryCount; attempt++)
        {
            // Never start a call that this claim may not outlive: another worker would take the message over.
            if (message.LeaseUntil - clock.GetUtcNow() <= External.NotificationMembershipEventsClient.EmailWait)
                break;
            // A request for more information that was answered, cancelled or replaced by a newer one would only confuse the applicant.
            if (fact.Status == BusinessRegistrationStatus.NEED_MORE_INFO && !await db.BusinessRegistrations.AnyAsync(x => x.RegistrationId == fact.RegistrationId && x.Status == fact.Status && x.ReviewedAt == message.OccurredAt, ct))
                return;
            var outcome = await sender.SendRegistrationEmailAsync(MembershipNotifications.DeterministicId($"registration-email:{message.EventId:D}:{attempt}"), applicant, company.DisplayName, fact.Status, fact.Reason, ct);
            if (outcome == RegistrationEmailOutcome.Sent)
                return;
            if (outcome == RegistrationEmailOutcome.Failed)
                break;
        }
        throw new BusinessException(503, "REGISTRATION_EMAIL_NOT_SENT");
    }

    private static readonly JsonSerializerOptions RegistrationJson = new(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };

    private async Task DeliverAsync(OutboxMessage message, CancellationToken ct)
    {
        if (message.PayloadVersion != 1)
            throw new BusinessException(400, "INVALID_MEMBERSHIP_NOTIFICATION_FACT");
        if (message.EventType == MembershipNotifications.CompanyStatusChanged)
        {
            await DeliverCompanyStatusAsync(message, ct);
            return;
        }

        if (message.EventType == MembershipNotifications.VerificationUpdated)
        {
            await DeliverVerificationAsync(message, ct);
            return;
        }

        if (message.EventType == MembershipNotifications.RegistrationDecided)
        {
            await DeliverRegistrationAsync(message, ct);
            return;
        }

        var fact = JsonSerializer.Deserialize<Fact>(message.Payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? throw new BusinessException(400, "INVALID_MEMBERSHIP_NOTIFICATION_FACT");
        if (fact.TenantId == Guid.Empty || fact.CompanyId == Guid.Empty)
            throw new BusinessException(400, "INVALID_MEMBERSHIP_NOTIFICATION_FACT");
        var company = await db.Companies.AsNoTracking().SingleOrDefaultAsync(x => x.CompanyId == fact.CompanyId, ct) ?? throw new BusinessException(400, "INVALID_MEMBERSHIP_NOTIFICATION_FACT");
        var membership = fact.MembershipId is { } id ? await db.Memberships.AsNoTracking().SingleOrDefaultAsync(x => x.MembershipId == id, ct) : null;
        string topic, title, body, objectType;
        Guid objectId;
        switch (message.EventType)
        {
            case MembershipNotifications.StatusChanged when membership is not null:
                (topic, title, objectType, objectId) = ("MEMBERSHIP_STATUS_CHANGED", fact.Action == PackageVoidReasons.PurchaseVoidAction ? "Đơn mua gói hội viên đã bị hủy" : "Cập nhật tư cách hội viên", "MEMBERSHIP", membership.MembershipId);
                body = fact.Action switch
                {
                    PackageVoidReasons.PurchaseVoidAction => $"Đơn mua gói hội viên của {company.DisplayName} chưa thanh toán đã bị hủy. Bạn có thể chọn gói và thanh toán lại.",
                    "LEFT" => $"{company.DisplayName} đã rời hiệp hội.",
                    "SUSPENDED" => $"Tư cách hội viên của {company.DisplayName} đã tạm ngưng.",
                    "TERMINATED" => $"Tư cách hội viên của {company.DisplayName} đã chấm dứt.",
                    "RESTORED" when fact.Status == "ACTIVE" => $"{company.DisplayName} đã được khôi phục quyền hội viên theo kỳ gói còn hiệu lực.",
                    "RESTORED" => $"{company.DisplayName} đã được bỏ tạm ngưng. Hãy mua gói để sử dụng quyền hội viên.",
                    _ => throw new BusinessException(400, "INVALID_MEMBERSHIP_NOTIFICATION_FACT")};
                if (!string.IsNullOrWhiteSpace(fact.Reason))
                    body += $" Lý do: {Clip(fact.Reason, 2000)}";
                break;
            case MembershipNotifications.Created when membership is not null:
                (topic, title, objectType, objectId) = ("MEMBERSHIP_JOIN_DECISION", "Yêu cầu gia nhập đã được chấp nhận", "MEMBERSHIP", membership.MembershipId);
                body = $"Hiệp hội đã chấp nhận {company.DisplayName} gia nhập. Hãy chọn gói hội viên và thanh toán để kích hoạt quyền hội viên.";
                break;
            case MembershipNotifications.JoinRequestedEvent when fact.ApplicationId is { } requestId:
                var request = await db.MembershipApplications.AsNoTracking().SingleOrDefaultAsync(x => x.ApplicationId == requestId, ct) ?? throw new BusinessException(400, "INVALID_MEMBERSHIP_NOTIFICATION_FACT");
                // Withdrawn or decided before delivery: nothing is left to review.
                if (request.Status != MembershipApplicationStatus.SUBMITTED)
                    return;
                (topic, title, objectType, objectId) = ("MEMBERSHIP_STATUS_CHANGED", "Hồ sơ gia nhập mới", "MEMBERSHIP_APPLICATION", requestId);
                body = $"{company.DisplayName} {(request.InvitationId is null ? "xin gia nhập hiệp hội" : "đã chấp nhận lời mời và gửi hồ sơ gia nhập")}." + (request.ExpiresAt is { } reviewBy ? $" Hãy xét duyệt trước {MembershipNotifications.Display(reviewBy)}." : "");
                break;
            case MembershipNotifications.JoinRejectedEvent when fact.ApplicationId is { } applicationId:
                var application = await db.MembershipApplications.AsNoTracking().SingleOrDefaultAsync(x => x.ApplicationId == applicationId, ct) ?? throw new BusinessException(400, "INVALID_MEMBERSHIP_NOTIFICATION_FACT");
                (topic, title, objectType, objectId) = ("MEMBERSHIP_JOIN_DECISION", "Yêu cầu gia nhập không được chấp nhận", "MEMBERSHIP_APPLICATION", applicationId);
                body = $"Hiệp hội đã từ chối yêu cầu gia nhập của {company.DisplayName}. Lý do: {Clip(application.DecisionReason ?? "Không có.", 1500)}";
                break;
            case MembershipNotifications.Activated when membership is not null:
                (topic, title, objectType, objectId) = ("MEMBERSHIP_ACTIVATED", "Gói hội viên đã được kích hoạt", "MEMBERSHIP", membership.MembershipId);
                body = membership.EndsAt is { } until ? $"Thanh toán của {company.DisplayName} đã được xác nhận. Quyền hội viên có hiệu lực đến {MembershipNotifications.Display(until)}." : $"Thanh toán của {company.DisplayName} đã được xác nhận. Quyền hội viên đã được kích hoạt.";
                break;
            case MembershipNotifications.Expired when membership is not null:
                (topic, title, objectType, objectId) = ("MEMBERSHIP_EXPIRED", "Gói hội viên đã hết hạn", "MEMBERSHIP", membership.MembershipId);
                body = $"Kỳ hội viên của {company.DisplayName} đã kết thúc. Hãy gia hạn gói để tiếp tục sử dụng quyền hội viên.";
                break;
            case MembershipNotifications.RenewalDue when membership is not null && fact.EndsAt is { } endsAt:
                // Skip if the term was already extended (paid renewal) or the membership is no longer active.
                if (membership.Status != MembershipStatus.ACTIVE || membership.EndsAt != endsAt)
                    return;
                var reminderPolicy = await db.MembershipReminderPolicies.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == membership.TenantId, ct);
                var activeDays = reminderPolicy?.DaysBefore ?? MembershipReminderActions.DefaultDaysBefore;
                // Disabling/changing the policy also stops not-yet-delivered reminders
                // queued under an old threshold. Already delivered mail is not resent.
                if (!activeDays.Any(day => MembershipNotifications.RenewalReminder(membership, TimeSpan.FromDays(day), clock.GetUtcNow()).EventId == message.EventId))
                    return;
                (topic, title, objectType, objectId) = ("MEMBERSHIP_RENEWAL_DUE", "Gói hội viên sắp hết hạn", "MEMBERSHIP", membership.MembershipId);
                body = $"Gói hội viên của {company.DisplayName} sẽ hết hạn lúc {MembershipNotifications.Display(endsAt)}. Gia hạn trước hạn để không gián đoạn quyền hội viên.";
                break;
            default:
                throw new BusinessException(400, "INVALID_MEMBERSHIP_NOTIFICATION_FACT");
        }

        body = Clip(new string (body.Select(c => char.IsControl(c) && c != '\n' ? ' ' : c).ToArray()), 1999);
        if (message.EventType == MembershipNotifications.JoinRequestedEvent || message.EventType == MembershipNotifications.StatusChanged && fact.Action == "LEFT")
        {
            var admins = await owners.AssociationAdminsAsync(fact.TenantId, ct);
            Rules.Require(admins.Count > 0, 503, "ASSOCIATION_ADMIN_LOOKUP_UNAVAILABLE");
            await sender.SendInAppAsync(new InAppNotice(message.EventId, topic, fact.TenantId, title, body, objectType, objectId, admins), ct);
            return;
        }

        var recipients = (await owners.LookupAsync(fact.TenantId, [company.CompanyId], ct)).DistinctBy(x => x.AccountId).ToArray();
        Rules.Require(recipients.Length > 0, 503, "BUSINESS_OWNER_UNAVAILABLE");
        await sender.SendInAppAsync(new InAppNotice(message.EventId, topic, fact.TenantId, title, body, objectType, objectId, recipients.Select(x => x.AccountId).ToArray()), ct);
        if (message.EventType == MembershipNotifications.RenewalDue)
            foreach (var owner in recipients)
                await sender.SendRenewalEmailAsync(MembershipNotifications.DeterministicId($"renewal-email:{message.EventId:D}:{owner.AccountId:D}"), owner, company.DisplayName, fact.EndsAt!.Value, ct);
    }

    private static string Clip(string value, int max) => value.Length <= max ? value : value[..max] + "…";
}

public sealed class MembershipNotificationWorker(IServiceScopeFactory scopes, IConfiguration configuration, TenantWorkScopes tenants, ILogger<MembershipNotificationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Runs only when the Company → Notification producer edge is configured (local bootstrap sets it).
        if (string.IsNullOrWhiteSpace(configuration["NotificationMembership:BaseUrl"]) && !configuration.GetValue("NotificationBroker:Enabled", false) || !configuration.GetValue("NotificationMembership:InAppEnabled", true))
            return;
        var lastScan = DateTimeOffset.MinValue;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (DateTimeOffset.UtcNow - lastScan >= TimeSpan.FromMinutes(30))
                {
                    // Memberships live with each association: scan every association; reminders go to the shared outbox.
                    await tenants.ForEachAsync(async _ =>
                    {
                        await using var scanScope = scopes.CreateAsyncScope();
                        await scanScope.ServiceProvider.GetRequiredService<MediatR.ISender>().Send(new BizConnect.CompanyMembership.Application.Features.MembershipNotices.Commands.QueueRenewalReminders.QueueRenewalRemindersCommand(), stoppingToken);
                    }, () => logger.LogWarning("Renewal reminder scan failed for one association; the next scan retries."), stoppingToken);
                    // Verification cases are platform-wide (public schema): one scan, not one per association.
                    await using (var verificationScope = scopes.CreateAsyncScope())
                        await verificationScope.ServiceProvider.GetRequiredService<MediatR.ISender>().Send(new BizConnect.CompanyMembership.Application.Features.MembershipNotices.Commands.QueueVerificationReminders.QueueVerificationRemindersCommand(), stoppingToken);
                    lastScan = DateTimeOffset.UtcNow;
                }

                for (var i = 0; i < 20; i++)
                {
                    await using var scope = scopes.CreateAsyncScope();
                    if (!await scope.ServiceProvider.GetRequiredService<MediatR.ISender>().Send(new BizConnect.CompanyMembership.Application.Features.MembershipNotices.Commands.DispatchMembershipOutbox.DispatchMembershipOutboxCommand(), stoppingToken))
                        break;
                }
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                logger.LogWarning("Membership notification cycle failed; durable outbox delivery will retry.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
