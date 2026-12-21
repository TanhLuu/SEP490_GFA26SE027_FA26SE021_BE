using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
using BizConnect.CommunityEvent.IntegrationTests.Common;
using BizConnect.CommunityEvent.IntegrationTests.Fixtures;
using BizConnect.Tenancy;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using System.Net.Http.Json;
using System.Text.Json;

namespace BizConnect.CommunityEvent.IntegrationTests.Features.Events;

public sealed class ParticipantEventListTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public Task OnlineDraftPersistsWithoutLinkAndDatabaseRejectsMixedLocations() => WithTenantDbAsync(async (tenant, db, now) =>
    {
        var draft = Domain.Rules.EventRules.Create(tenant, Guid.NewGuid(),
            new("Online draft", now.AddDays(1), now.AddDays(2), EventFormat: EventFormat.ONLINE), now);
        db.Events.Add(draft);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var saved = db.Events.Single(e => e.EventId == draft.EventId);
        Assert.Equal(EventFormat.ONLINE, saved.EventFormat);
        Assert.Null(saved.OnlineUrl);
        saved.VenueName = "Hall";
        var error = await Assert.ThrowsAsync<Microsoft.EntityFrameworkCore.DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal("ck_events_format", Assert.IsType<Npgsql.PostgresException>(error.InnerException).ConstraintName);
    });
    [Fact]
    public async Task ParticipantSeesFormatButOnlyConfirmedRegistrationGetsCurrentMeetingLink()
    {
        var tenant = await TenantAsync();
        Authenticate(tenant, owner: true);
        var now = Factory.Clock.GetUtcNow();
        const string link = "https://meet.example.org/private";
        var meeting = Domain.Rules.EventRules.Create(tenant, Guid.NewGuid(),
            new("Online meeting", now.AddHours(1), now.AddHours(2), EventFormat: EventFormat.ONLINE, OnlineUrl: link), now);
        Domain.Rules.EventRules.Transition(meeting, "publish", now);
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        db.Events.Add(meeting);
        await db.SaveChangesAsync();

        var route = $"/api/tenants/{tenant}/events/{meeting.EventId}";
        var before = await Client.GetFromJsonAsync<JsonElement>(route);
        Assert.Equal("ONLINE", before.GetProperty("eventFormat").GetString());
        Assert.True(before.GetProperty("onlineUrlHidden").GetBoolean());
        Assert.DoesNotContain(link, before.GetRawText());

        db.EventRegistrations.Add(new EventRegistration
        {
            RegistrationId = Guid.NewGuid(), EventId = meeting.EventId, AccountId = Factory.Iam.Account,
            CompanyId = Factory.Iam.Company, RegisteredAt = now, Status = EventRegistrationStatus.CONFIRMED
        });
        await db.SaveChangesAsync();
        var confirmed = await Client.GetFromJsonAsync<JsonElement>(route);
        Assert.Equal(link, confirmed.GetProperty("onlineUrl").GetString());

        Factory.Clock.Advance(TimeSpan.FromHours(2));
        var ended = await Client.GetFromJsonAsync<JsonElement>(route);
        Assert.DoesNotContain(link, ended.GetRawText());
    }
}
