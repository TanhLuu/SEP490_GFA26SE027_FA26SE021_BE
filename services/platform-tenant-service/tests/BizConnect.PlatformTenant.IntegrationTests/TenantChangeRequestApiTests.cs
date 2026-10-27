using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

/// <summary>Association change requests: values change only when the platform approves, proposed contacts are encrypted,
/// one request is open at a time, and the profile history is append-only.</summary>
[Collection("PostgreSql verification")]
public sealed class TenantChangeRequestApiTests
{
    private static readonly DateTimeOffset Now = new(2027, 11, 1, 8, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    [PostgreSqlFact]
    [Trait("Category", "Critical")]
    public async Task ApprovedChangeIsAppliedOnlyByThePlatformAndRecorded()
    {
        await using var factory = Factory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var setup = await TenantOperationsApiTests.CreateActiveTenantAsync(factory, admin, admin, withQuota: false);
        using var tenantAdmin = factory.CreateAuthenticatedClient(tenantId: setup.TenantId, role: "ASSOCIATION_ADMIN");
        var route = $"/api/tenants/{setup.TenantId}";

        // The free profile endpoint no longer accepts identity or contact values.
        using (var spoof = await tenantAdmin.PutAsJsonAsync($"{route}/profile", new { displayName = "Spoof", description = "x" }))
            Assert.Equal(HttpStatusCode.BadRequest, spoof.StatusCode);

        var created = await Send<TenantChangeRequestView>(tenantAdmin, HttpMethod.Post, $"{route}/change-requests",
            new TenantChangeRequestInput("Đổi tên và email theo quyết định mới", LegalName: "Hiệp hội Mới", DisplayName: "Tên Mới",
                ContactEmail: "lienhe.moi@example.test"), HttpStatusCode.Created);
        var requestId = created.Request.RequestId;
        Assert.Equal(TenantChangeRequestStatus.AWAITING_TENANT, created.Request.Status);
        // A second open request is refused.
        await Send<object>(tenantAdmin, HttpMethod.Post, $"{route}/change-requests",
            new TenantChangeRequestInput("Một yêu cầu khác nữa", AddressText: "Địa chỉ khác"), HttpStatusCode.Conflict);
        // A legal name change needs evidence before it can be submitted.
        await Send<object>(tenantAdmin, HttpMethod.Post, $"{route}/change-requests/{requestId}/submit",
            new TenantChangeVersion(created.Request.Version), HttpStatusCode.Conflict);
        using (var form = new MultipartFormDataContent())
        {
            var pdf = new ByteArrayContent("%PDF-1.4 decision"u8.ToArray());
            pdf.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            form.Add(new StringContent(created.Request.Version.ToString()), "version");
            form.Add(pdf, "file", "quyet-dinh.pdf");
            using var upload = await tenantAdmin.PostAsync($"{route}/change-requests/{requestId}/attachments", form);
            Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        }
        var current = await Send<TenantChangeRequestView>(tenantAdmin, HttpMethod.Get, $"{route}/change-requests/{requestId}", null, HttpStatusCode.OK);
        var submitted = await Send<TenantChangeRequestView>(tenantAdmin, HttpMethod.Post, $"{route}/change-requests/{requestId}/submit",
            new TenantChangeVersion(current.Request.Version), HttpStatusCode.OK);
        // Nothing changes before the platform approves.
        Assert.NotEqual("Hiệp hội Mới", (await Profile(factory, setup.TenantId)).LegalName);

        // Proposed contacts never reach the database in clear text.
        Assert.DoesNotContain("lienhe.moi@example.test", await RawProposedEmail(factory, requestId));

        // Only the platform decides; the association cannot approve its own request.
        await Send<object>(tenantAdmin, HttpMethod.Post, $"/api/admin/tenant-change-requests/{requestId}/approve",
            new TenantChangeDecision(submitted.Request.Version), HttpStatusCode.Forbidden);
        var queue = await Send<List<TenantChangeRequestView>>(admin, HttpMethod.Get, "/api/admin/tenant-change-requests", null, HttpStatusCode.OK);
        Assert.Contains(queue, x => x.Request.RequestId == requestId);
        var approved = await Send<TenantChangeRequestView>(admin, HttpMethod.Post, $"/api/admin/tenant-change-requests/{requestId}/approve",
            new TenantChangeDecision(submitted.Request.Version), HttpStatusCode.OK);
        Assert.Equal(TenantChangeRequestStatus.APPROVED, approved.Request.Status);

        var after = await Profile(factory, setup.TenantId);
        Assert.Equal(("Hiệp hội Mới", "Tên Mới", "lienhe.moi@example.test"), (after.LegalName, after.DisplayName, after.ContactEmail));
        Assert.Equal("Hiệp hội Mới", (await tenantAdmin.GetFromJsonAsync<TenantProfileResponse>($"{route}/profile", Json))!.LegalName);
        var history = await Send<List<TenantProfileChangeView>>(tenantAdmin, HttpMethod.Get, $"{route}/profile-changes", null, HttpStatusCode.OK);
        Assert.Equal(new[] { "CONTACT_EMAIL", "DISPLAY_NAME", "LEGAL_NAME" }, history.Select(x => x.Field).Order());
        Assert.All(history, x => Assert.Equal(TenantProfileChangeSource.REQUEST_APPROVED, x.Source));
    }

    [PostgreSqlFact]
    public async Task MigratedProfileHistoryIsAppendOnly()
    {
        // API scenarios build tables from the model; the trigger only exists on the real migration chain.
        using var isolated = new PostgreSqlTestDatabase();
        var schema = new NpgsqlConnectionStringBuilder(isolated.ConnectionString).SearchPath;
        await using var db = new PlatformTenantDbContext(new DbContextOptionsBuilder<PlatformTenantDbContext>()
            .UseNpgsql(isolated.ConnectionString, options => options.MigrationsHistoryTable("__EFMigrationsHistory", schema)).Options);
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "HISTORY", "History association", Guid.NewGuid(), Now);
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO tenant_profile_changes (change_id, tenant_id, field, source, changed_by_account_id, changed_at) VALUES ({Guid.NewGuid()}, {tenant.TenantId}, {"DESCRIPTION"}, {"TENANT_EDIT"}, {Guid.NewGuid()}, {Now})");

        foreach (var sql in new[] { "UPDATE tenant_profile_changes SET field = 'LOGO'", "DELETE FROM tenant_profile_changes", "TRUNCATE tenant_profile_changes" })
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql));
            Assert.Equal("55000", error.SqlState);
        }
    }

    [PostgreSqlFact]
    public async Task RejectionKeepsValues_AndAFreeDescriptionEditIsRecorded()
    {
        await using var factory = Factory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var setup = await TenantOperationsApiTests.CreateActiveTenantAsync(factory, admin, admin, withQuota: false);
        using var tenantAdmin = factory.CreateAuthenticatedClient(tenantId: setup.TenantId, role: "ASSOCIATION_ADMIN");
        var route = $"/api/tenants/{setup.TenantId}";
        var before = await Profile(factory, setup.TenantId);

        var created = await Send<TenantChangeRequestView>(tenantAdmin, HttpMethod.Post, $"{route}/change-requests",
            new TenantChangeRequestInput("Đổi số điện thoại liên hệ", ContactPhone: "0912345678"), HttpStatusCode.Created);
        var requestRoute = $"{route}/change-requests/{created.Request.RequestId}";
        var sent = await Send<TenantChangeRequestView>(tenantAdmin, HttpMethod.Post, $"{requestRoute}/submit",
            new TenantChangeVersion(created.Request.Version), HttpStatusCode.OK);
        // Before the platform decides, the association recalls the request to edit it and sends it again.
        await Send<object>(tenantAdmin, HttpMethod.Put, requestRoute,
            new TenantChangeRequestUpdate(sent.Request.Version, "Đổi số điện thoại liên hệ", ContactPhone: "0987654321"), HttpStatusCode.Conflict);
        var recalled = await Send<TenantChangeRequestView>(tenantAdmin, HttpMethod.Post, $"{requestRoute}/recall",
            new TenantChangeVersion(sent.Request.Version), HttpStatusCode.OK);
        Assert.Equal(TenantChangeRequestStatus.AWAITING_TENANT, recalled.Request.Status);
        var edited = await Send<TenantChangeRequestView>(tenantAdmin, HttpMethod.Put, requestRoute,
            new TenantChangeRequestUpdate(recalled.Request.Version, "Đổi số điện thoại liên hệ", ContactPhone: "0912345678"), HttpStatusCode.OK);
        var submitted = await Send<TenantChangeRequestView>(tenantAdmin, HttpMethod.Post, $"{requestRoute}/submit",
            new TenantChangeVersion(edited.Request.Version), HttpStatusCode.OK);
        await Send<object>(admin, HttpMethod.Post, $"/api/admin/tenant-change-requests/{created.Request.RequestId}/reject",
            new TenantChangeDecision(submitted.Request.Version), HttpStatusCode.BadRequest); // A rejection needs a reason.
        await Send<TenantChangeRequestView>(admin, HttpMethod.Post, $"/api/admin/tenant-change-requests/{created.Request.RequestId}/reject",
            new TenantChangeDecision(submitted.Request.Version, "Số điện thoại không thuộc hiệp hội"), HttpStatusCode.OK);
        Assert.Equal(before.ContactPhone, (await Profile(factory, setup.TenantId)).ContactPhone);

        var stamp = (await tenantAdmin.GetFromJsonAsync<TenantProfileResponse>($"{route}/profile", Json))!.UpdatedAt;
        using (var update = await tenantAdmin.PutAsJsonAsync($"{route}/profile", new UpdateTenantProfileRequest("Mô tả mới của hiệp hội", stamp), Json))
            Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var history = await Send<List<TenantProfileChangeView>>(tenantAdmin, HttpMethod.Get, $"{route}/profile-changes", null, HttpStatusCode.OK);
        var change = Assert.Single(history);
        Assert.Equal(("DESCRIPTION", TenantProfileChangeSource.TENANT_EDIT), (change.Field, change.Source));
    }

    private sealed record ProfileValues(string LegalName, string DisplayName, string? ContactEmail, string? ContactPhone);

    private static async Task<ProfileValues> Profile(PlatformTenantWebApplicationFactory factory, Guid tenantId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var tenant = await db.Tenants.AsNoTracking().Include(x => x.Profile).SingleAsync(x => x.TenantId == tenantId);
        return new(tenant.LegalName, tenant.Profile!.DisplayName, tenant.Profile.ContactEmail, tenant.Profile.ContactPhone);
    }

    private static async Task<string> RawProposedEmail(PlatformTenantWebApplicationFactory factory, Guid requestId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        return await db.Database.SqlQueryRaw<string>(
            "SELECT proposed_contact_email AS \"Value\" FROM tenant_change_requests WHERE request_id = {0}", requestId).SingleAsync();
    }

    private static async Task<T> Send<T>(HttpClient client, HttpMethod method, string path, object? body, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body, options: Json) };
        using var response = await client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"{method} {path}: expected {expected}, got {response.StatusCode}: {text}");
        return expected is HttpStatusCode.OK or HttpStatusCode.Created ? JsonSerializer.Deserialize<T>(text, Json)! : default!;
    }

    private static PlatformTenantWebApplicationFactory Factory()
    {
        var factory = new PlatformTenantWebApplicationFactory(true);
        factory.Clock.SetUtcNow(Now);
        return factory;
    }
}
