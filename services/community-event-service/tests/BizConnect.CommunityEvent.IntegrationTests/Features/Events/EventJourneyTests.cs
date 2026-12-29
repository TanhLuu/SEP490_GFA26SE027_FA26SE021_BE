using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentVerified;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.CommunityEvent.IntegrationTests.Common;
using BizConnect.CommunityEvent.IntegrationTests.Fixtures;
using BizConnect.Tenancy;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests.Features.Events;

[Trait("Flow", "MF04")]
public sealed class EventJourneyTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Members_SeeAndJoinAnEventOnlyAfterItIsPublished()
    {
        var tenant = await TenantAsync();
        var now = Factory.Clock.GetUtcNow();
        Authenticate(tenant);
        var draft = await PostAsync($"/api/tenants/{tenant}/events", new
        {
            title = "Hội thảo xuất khẩu", startsAt = now.AddDays(5), endsAt = now.AddDays(5).AddHours(3), capacity = 20,
            registrationClosesAt = now.AddDays(4), venueName = "Hội trường A", addressText = "12 Nguyễn Huệ, Thành phố Hồ Chí Minh"
        });
        var id = draft.GetProperty("eventId").GetGuid();
        Assert.Equal("DRAFT", draft.GetProperty("status").GetString());

        Authenticate(tenant, owner: true);
        Assert.Empty(await AvailableAsync(tenant));
        Authenticate(tenant);
        await PostAsync($"/api/tenants/{tenant}/events/{id}/publish", new { version = draft.GetProperty("version").GetInt64() });

        Authenticate(tenant, owner: true);
        Assert.Equal(id, Assert.Single(await AvailableAsync(tenant)).GetProperty("eventId").GetGuid());
        var mine = await PostAsync($"/api/tenants/{tenant}/events/{id}/registrations", new { });
        Assert.Equal("CONFIRMED", mine.GetProperty("status").GetString());
    }

    [Fact]
    public async Task PaidSeat_IsConfirmedOnceWhenBillingReportsThePayment()
    {
        var tenant = await TenantAsync();
        var item = await SeedEventAsync(tenant, paid: true);
        var invoice = Guid.NewGuid();
        var registration = await SeedRegistrationAsync(tenant, item, EventRegistrationStatus.PENDING_PAYMENT, invoice);
        var notice = new EventFeeNotice(Guid.NewGuid(), "EventFeePaymentVerified", 1, tenant, item.EventId, registration.RegistrationId,
            registration.AccountId, registration.CompanyId, invoice, Factory.Clock.GetUtcNow());

        foreach (var _ in Enumerable.Range(0, 2))
            using (TenantData.ForTenant(tenant))
            using (var scope = Factory.Services.CreateScope())
                await scope.ServiceProvider.GetRequiredService<ISender>().Send(new HandleEventFeePaymentVerifiedCommand(notice));

        Assert.Equal(EventRegistrationStatus.CONFIRMED, (await ReadAsync(tenant, db => db.EventRegistrations.AsNoTracking().SingleAsync())).Status);
        Assert.Equal(1, await ReadAsync(tenant, db => db.InboxMessages.CountAsync()));
    }

    [Fact]
    public async Task CancelledSeat_GoesToTheFirstCompanyWaiting()
    {
        var tenant = await TenantAsync();
        var item = await SeedEventAsync(tenant);
        var mine = await SeedRegistrationAsync(tenant, item, EventRegistrationStatus.CONFIRMED);
        var waiting = await SeedRegistrationAsync(tenant, item, EventRegistrationStatus.WAITLISTED, account: Guid.NewGuid());

        Authenticate(tenant, owner: true);
        await PostAsync($"/api/tenants/{tenant}/events/{item.EventId}/registrations/me/cancel", new { version = mine.Version });

        var rows = await ReadAsync(tenant, db => db.EventRegistrations.AsNoTracking().ToDictionaryAsync(x => x.RegistrationId, x => x.Status));
        Assert.Equal((EventRegistrationStatus.CANCELLED, EventRegistrationStatus.CONFIRMED), (rows[mine.RegistrationId], rows[waiting.RegistrationId]));
    }

    [Fact]
    public async Task ManualCheckIn_IsWithdrawnOnlyByTheAdministrator()
    {
        var tenant = await TenantAsync();
        var item = await SeedEventAsync(tenant, duringEvent: true);
        var registration = await SeedRegistrationAsync(tenant, item, EventRegistrationStatus.CONFIRMED);
        var route = $"/api/tenants/{tenant}/events/{item.EventId}/registrations/{registration.RegistrationId}/check-in/manual";

        Authenticate(tenant);
        await PostAsync(route, new { });
        var attendance = await ReadAsync(tenant, db => db.Attendances.AsNoTracking().SingleAsync());
        Assert.Equal((AttendanceMethod.MANUAL, (Guid?)Factory.Iam.Account), (attendance.Method, attendance.CheckedInByAccountId));

        var revoke = $"{route}/{attendance.AttendanceId}/revoke";
        using (var refused = await Client.PostAsJsonAsync(revoke, new { reason = "Ghi nhầm người" }))
            Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Factory.Iam.Administrator = true;
        Authenticate(tenant);
        using (var revoked = await Client.PostAsJsonAsync(revoke, new { reason = "Ghi nhầm người" }))
            Assert.Equal(HttpStatusCode.NoContent, revoked.StatusCode);

        var page = await Client.GetFromJsonAsync<JsonElement>($"/api/tenants/{tenant}/events/{item.EventId}/attendance");
        Assert.Empty(page.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task FeeOfACancelledEvent_IsRecordedAsReturnedOnlyByTheAdministratorWithABankReference()
    {
        var tenant = await TenantAsync();
        var item = await SeedEventAsync(tenant, paid: true);
        var registration = await SeedRegistrationAsync(tenant, item, EventRegistrationStatus.CONFIRMED, Guid.NewGuid());
        Factory.Iam.Administrator = true;
        Authenticate(tenant);
        await PostAsync($"/api/tenants/{tenant}/events/{item.EventId}/cancel", new { version = item.Version, reason = "Diễn giả vắng mặt" });
        Assert.Equal(EventStatus.CANCELLED, (await ReadAsync(tenant, db => db.Events.AsNoTracking().SingleAsync())).Status);

        var route = $"/api/tenants/{tenant}/events/{item.EventId}/registrations/{registration.RegistrationId}/refund";
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        using (var silent = await Client.PostAsJsonAsync(route, new { refundedOn = today, note = "" }))
            await AssertErrorAsync(silent, HttpStatusCode.BadRequest, "EVENT_FEE_REFUND_REFERENCE_REQUIRED");
        var recorded = await PostAsync(route, new { refundedOn = today, note = "FT26123456789" });
        Assert.Equal("FT26123456789", recorded.GetProperty("refund").GetProperty("note").GetString());

        Factory.Iam.Administrator = false;
        Authenticate(tenant);
        using var staff = await Client.PostAsJsonAsync(route, new { refundedOn = today, note = "FT26123456789" });
        await AssertErrorAsync(staff, HttpStatusCode.Forbidden, "EVENT_FEE_REFUND_ADMIN_ONLY");
    }

    private async Task<JsonElement> PostAsync(string path, object body)
    {
        using var response = await Client.PostAsJsonAsync(path, body);
        var content = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode} {path}: {content}");
        return JsonSerializer.Deserialize<JsonElement>(content);
    }

    private async Task<JsonElement[]> AvailableAsync(Guid tenant) =>
        (await Client.GetFromJsonAsync<JsonElement>($"/api/tenants/{tenant}/events/available")).GetProperty("items").EnumerateArray().ToArray();

    private async Task<EventRegistration> SeedRegistrationAsync(Guid tenant, Event item, EventRegistrationStatus status, Guid? invoice = null, Guid? account = null)
    {
        var now = Factory.Clock.GetUtcNow();
        var registration = new EventRegistration
        {
            RegistrationId = Guid.NewGuid(), EventId = item.EventId, AccountId = account ?? Factory.Iam.Account,
            CompanyId = account is null ? Factory.Iam.Company : Guid.NewGuid(), MembershipId = account is null ? Factory.Iam.Membership : Guid.NewGuid(),
            Status = status, RegisteredAt = now, BillingInvoiceId = invoice,
            HoldExpiresAt = status == EventRegistrationStatus.PENDING_PAYMENT ? now.AddMinutes(15) : null
        };
        await ReadAsync(tenant, async db => { db.EventRegistrations.Add(registration); return await db.SaveChangesAsync(); });
        return registration;
    }

    private async Task<T> ReadAsync<T>(Guid tenant, Func<CommunityEventDbContext, Task<T>> action)
    {
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>());
    }
}
