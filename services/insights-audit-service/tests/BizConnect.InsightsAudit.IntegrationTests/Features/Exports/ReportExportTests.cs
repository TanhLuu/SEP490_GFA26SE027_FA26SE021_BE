using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Application.Features.Exports.Commands.ProcessExports;
using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Infrastructure.Persistence;
using BizConnect.InsightsAudit.IntegrationTests.Fixtures;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace BizConnect.InsightsAudit.IntegrationTests.Features.Exports;

[Collection(TestCollection.Name)]
public sealed class ReportExportTests : IAsyncLifetime
{
    private readonly PostgreSqlFixture fixture;
    private IntegrationWebApplicationFactory factory = null!;
    private HttpClient client = null!;
    private readonly (DateTimeOffset Start, DateTimeOffset End) period = (new DateTimeOffset(DateTime.UtcNow.Date.AddDays(-2), TimeSpan.Zero), new DateTimeOffset(DateTime.UtcNow.Date.AddDays(-1), TimeSpan.Zero));
    public ReportExportTests(PostgreSqlFixture fixture) => this.fixture = fixture;
    public async Task InitializeAsync()
    { await fixture.ResetAsync(); factory = new(fixture); factory.Iam.Permissions.Add("INSIGHTS_AUDIT_READ"); client = factory.CreateClient(); Authenticate(); }
    public async Task DisposeAsync() { client.Dispose(); await factory.DisposeAsync(); }
    private void Authenticate() => client.DefaultRequestHeaders.Authorization = new("Bearer", factory.AccessToken());
    private async Task CaptureAsync(Guid tenant, decimal value)
    {
        using var scope = factory.Services.CreateScope(); await scope.ServiceProvider.GetRequiredService<IReportStore>().CaptureAsync(
            new OwnerMetric("company-membership-service", "MEMBERSHIP_ACTIVE", tenant, "NONE", null, null, value, period.Start, period.End, period.Start.AddHours(12)), CancellationToken.None);
    }
    private async Task WithDbAsync(Func<InsightsAuditDbContext, Task> action)
    { using var scope = factory.Services.CreateScope(); await action(scope.ServiceProvider.GetRequiredService<InsightsAuditDbContext>()); }
    private Task RecordAsync(Guid tenant, string action) => WithDbAsync(async db =>
    {
        db.AuditEvents.Add(new AuditEvent { AuditEventId = Guid.NewGuid(), TenantId = tenant, Category = AuditCategory.ADMIN, Action = action, ActorType = AuditActorType.ACCOUNT,
            ActorId = Guid.NewGuid(), ResourceType = "MeasurementUnit", ResourceId = Guid.NewGuid(), Result = "SUCCESS", OccurredAt = period.Start.AddHours(12), IngestedAt = period.Start.AddHours(12) });
        await db.SaveChangesAsync();
    });
    private Task<HttpResponseMessage> ExportAsync() => client.PostAsJsonAsync($"/api/insights/tenants/{factory.Iam.Tenant}/audit-exports", new AuditFilter(period.Start, period.End));
    private static async Task ErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    { var body = await response.Content.ReadAsStringAsync(); Assert.True(response.StatusCode == status, body); using var json = JsonDocument.Parse(body); Assert.Equal(code, json.RootElement.GetProperty("code").GetString()); }
    [Fact]
    public async Task StaffWithoutExportPermission_IsForbiddenAndCreatesNoJob()
    {
        factory.Iam.Permissions.Remove("INSIGHTS_EXPORT");
        using var response = await ExportAsync(); await ErrorAsync(response, HttpStatusCode.Forbidden, "FORBIDDEN");
        await WithDbAsync(async db => { Assert.Empty(await db.AuditExports.ToListAsync()); Assert.Empty(await db.AuditEvents.ToListAsync()); });
    }
    [Fact]
    public async Task ExcelExport_ProcessesRealRowsAndDownloadsValidWorkbook()
    {
        await RecordAsync(factory.Iam.Tenant, "OWN_ACTION"); await RecordAsync(Guid.NewGuid(), "FOREIGN_ACTION");
        using var response = await ExportAsync(); Assert.True(response.StatusCode == HttpStatusCode.Accepted, await response.Content.ReadAsStringAsync());
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()); var id = body.RootElement.GetProperty("id").GetGuid();
        using (var scope = factory.Services.CreateScope()) Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<ISender>().Send(new ProcessExportsCommand()));
        await WithDbAsync(async db => { var job = await db.AuditExports.SingleAsync(); Assert.Equal(ExportJobStatus.READY, job.Status); Assert.Equal(factory.Iam.Tenant, job.TenantId); Assert.Equal(factory.Iam.Account, job.RequestedByAccountId); });
        using var download = await client.GetAsync($"/api/insights/tenants/{factory.Iam.Tenant}/audit-exports/{id}/download"); Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", download.Content.Headers.ContentType!.MediaType);
        var bytes = await download.Content.ReadAsByteArrayAsync(); Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), download.Headers.GetValues("X-Checksum-Sha256").Single());
        using var archive = new ZipArchive(new MemoryStream(bytes)); Assert.NotNull(archive.GetEntry("[Content_Types].xml"));
        using var reader = new StreamReader(archive.GetEntry("xl/worksheets/sheet1.xml")!.Open()); var sheet = await reader.ReadToEndAsync();
        Assert.Contains("OWN_ACTION", sheet); Assert.DoesNotContain("FOREIGN_ACTION", sheet);
    }
    [Fact]
    public async Task StaffExportingAnotherTenantLog_IsForbidden()
    {
        using var response = await client.PostAsJsonAsync($"/api/insights/tenants/{Guid.NewGuid()}/audit-exports", new AuditFilter(period.Start, period.End)); await ErrorAsync(response, HttpStatusCode.Forbidden, "FORBIDDEN");
        await WithDbAsync(async db => Assert.Empty(await db.AuditExports.ToListAsync()));
    }
    [Fact]
    public async Task ExportJob_IsVisibleOnlyToRequestingAccount()
    {
        using var response = await ExportAsync(); Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()); var id = body.RootElement.GetProperty("id").GetGuid();
        factory.Iam.Account = Guid.NewGuid(); Authenticate();
        using var status = await client.GetAsync($"/api/insights/tenants/{factory.Iam.Tenant}/audit-exports/{id}"); await ErrorAsync(status, HttpStatusCode.NotFound, "EXPORT_NOT_FOUND");
        using var list = await client.GetAsync($"/api/insights/tenants/{factory.Iam.Tenant}/exports"); Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        using var json = JsonDocument.Parse(await list.Content.ReadAsStringAsync()); Assert.Equal(0, json.RootElement.GetArrayLength());
    }
    [Fact]
    public async Task RlsConnectionScope_OnlyReadsCurrentTenantWithoutWhereClause()
    {
        var a = factory.Iam.Tenant; var b = Guid.NewGuid(); await CaptureAsync(a, 7); await CaptureAsync(b, 999);
        await using var connection = new NpgsqlConnection(fixture.ConnectionString); await connection.OpenAsync();
        await using (var role = new NpgsqlCommand("SELECT rolsuper OR rolbypassrls FROM pg_roles WHERE rolname=current_user", connection)) Assert.False((bool)(await role.ExecuteScalarAsync())!);
        await using (var flags = new NpgsqlCommand("SELECT relrowsecurity AND relforcerowsecurity FROM pg_class WHERE oid='public.\"MetricSnapshot\"'::regclass", connection)) Assert.True((bool)(await flags.ExecuteScalarAsync())!);
        foreach (var tenant in new[] { a, b })
        {
            await using var scope = new NpgsqlCommand("SELECT set_config('app.tenant_scope','tenant',false),set_config('app.tenant_id',@tenant,false)", connection); scope.Parameters.AddWithValue("tenant", tenant.ToString()); await scope.ExecuteNonQueryAsync();
            await using var query = new NpgsqlCommand("SELECT tenant_id FROM \"MetricSnapshot\"", connection); await using var rows = await query.ExecuteReaderAsync(); Assert.True(await rows.ReadAsync()); Assert.Equal(tenant, rows.GetGuid(0)); Assert.False(await rows.ReadAsync());
        }
    }
    [Fact]
    public async Task RlsConnectionScope_RejectsMovingSnapshotToAnotherTenant()
    {
        await CaptureAsync(factory.Iam.Tenant, 7); await using var connection = new NpgsqlConnection(fixture.ConnectionString); await connection.OpenAsync();
        await using var scope = new NpgsqlCommand("SELECT set_config('app.tenant_scope','tenant',false),set_config('app.tenant_id',@tenant,false)", connection); scope.Parameters.AddWithValue("tenant", factory.Iam.Tenant.ToString()); await scope.ExecuteNonQueryAsync();
        await using var update = new NpgsqlCommand("UPDATE \"MetricSnapshot\" SET tenant_id=@other", connection); update.Parameters.AddWithValue("other", Guid.NewGuid());
        var error = await Assert.ThrowsAsync<PostgresException>(() => update.ExecuteNonQueryAsync()); Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
        await WithDbAsync(async db => Assert.Equal(factory.Iam.Tenant, (await db.MetricSnapshots.SingleAsync()).TenantId));
    }
}
