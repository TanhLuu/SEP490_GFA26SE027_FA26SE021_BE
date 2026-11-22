using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Application.Features.Exports.Commands.ProcessExports;
using BizConnect.InsightsAudit.Application.Features.Reports;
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
    private readonly PeriodFilter period = new(new DateTimeOffset(DateTime.UtcNow.Date.AddDays(-2), TimeSpan.Zero), new DateTimeOffset(DateTime.UtcNow.Date.AddDays(-1), TimeSpan.Zero));
    public ReportExportTests(PostgreSqlFixture fixture) => this.fixture = fixture;
    public async Task InitializeAsync()
    { await fixture.ResetAsync(); factory = new(fixture); client = factory.CreateClient(); Authenticate(); }
    public async Task DisposeAsync() { client.Dispose(); await factory.DisposeAsync(); }
    private void Authenticate() => client.DefaultRequestHeaders.Authorization = new("Bearer", factory.AccessToken());
    private async Task CaptureAsync(Guid tenant, decimal value)
    {
        using var scope = factory.Services.CreateScope(); await scope.ServiceProvider.GetRequiredService<IReportStore>().CaptureAsync(
            new OwnerMetric("company-membership-service", "MEMBERSHIP_ACTIVE", tenant, "NONE", null, null, value, period.Start, period.End, period.Start.AddHours(12)), CancellationToken.None);
    }
    private async Task WithDbAsync(Func<InsightsAuditDbContext, Task> action)
    { using var scope = factory.Services.CreateScope(); await action(scope.ServiceProvider.GetRequiredService<InsightsAuditDbContext>()); }
    private Task<HttpResponseMessage> ExportAsync(string format = "XLSX") => client.PostAsJsonAsync($"/api/insights/tenants/{factory.Iam.Tenant}/report-exports", new ExportInput("MEMBERSHIP", format, period));
    private string ReportRoute(Guid tenant) => $"/api/insights/tenants/{tenant}/reports/MEMBERSHIP?start={Uri.EscapeDataString(period.Start.ToString("o"))}&end={Uri.EscapeDataString(period.End.ToString("o"))}";
    private static async Task ErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    { var body = await response.Content.ReadAsStringAsync(); Assert.True(response.StatusCode == status, body); using var json = JsonDocument.Parse(body); Assert.Equal(code, json.RootElement.GetProperty("code").GetString()); }
    [Fact]
    public async Task StaffWithoutExportPermission_IsForbiddenAndCreatesNoJob()
    {
        factory.Iam.Permissions.Remove("INSIGHTS_EXPORT"); await CaptureAsync(factory.Iam.Tenant, 7);
        using var response = await ExportAsync(); await ErrorAsync(response, HttpStatusCode.Forbidden, "FORBIDDEN");
        await WithDbAsync(async db => { Assert.Empty(await db.ReportExports.ToListAsync()); Assert.Empty(await db.AuditEvents.ToListAsync()); });
    }
    [Theory]
    [InlineData("CSV")]
    [InlineData("PDF")]
    public async Task NonExcelExport_IsRejectedWithoutJob(string format)
    {
        await CaptureAsync(factory.Iam.Tenant, 7); using var response = await ExportAsync(format); await ErrorAsync(response, HttpStatusCode.BadRequest, "FORMAT_NOT_SUPPORTED");
        await WithDbAsync(async db => Assert.Empty(await db.ReportExports.ToListAsync()));
    }
    [Fact]
    public async Task ExcelExport_ProcessesRealRowsAndDownloadsValidWorkbook()
    {
        await CaptureAsync(factory.Iam.Tenant, 7); await CaptureAsync(Guid.NewGuid(), 999999);
        using var response = await ExportAsync(); Assert.True(response.StatusCode == HttpStatusCode.Accepted, await response.Content.ReadAsStringAsync());
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()); var id = body.RootElement.GetProperty("id").GetGuid();
        using (var scope = factory.Services.CreateScope()) Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<ISender>().Send(new ProcessExportsCommand()));
        await WithDbAsync(async db => { var job = await db.ReportExports.SingleAsync(); Assert.Equal(ExportJobStatus.READY, job.Status); Assert.Equal(factory.Iam.Tenant, job.TenantId); Assert.Equal(factory.Iam.Account, job.RequestedByAccountId); });
        using var download = await client.GetAsync($"/api/insights/tenants/{factory.Iam.Tenant}/report-exports/{id}/download"); Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", download.Content.Headers.ContentType!.MediaType);
        var bytes = await download.Content.ReadAsByteArrayAsync(); Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), download.Headers.GetValues("X-Checksum-Sha256").Single());
        using var archive = new ZipArchive(new MemoryStream(bytes)); Assert.NotNull(archive.GetEntry("[Content_Types].xml"));
        using var reader = new StreamReader(archive.GetEntry("xl/worksheets/sheet1.xml")!.Open()); var sheet = await reader.ReadToEndAsync();
        var xml = System.Xml.Linq.XDocument.Parse(sheet); System.Xml.Linq.XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        var cell = Assert.Single(xml.Descendants(ns + "c"), x => (string?)x.Attribute("r") == "B6");
        Assert.Equal("7", cell.Element(ns + "v")!.Value); Assert.DoesNotContain("999999", sheet);
    }
    [Fact]
    public async Task Report_ReadsOnlyCallersTenantMetrics()
    {
        await CaptureAsync(factory.Iam.Tenant, 7); await CaptureAsync(Guid.NewGuid(), 999);
        using var response = await client.GetAsync(ReportRoute(factory.Iam.Tenant)); Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var result = await response.Content.ReadFromJsonAsync<ReportResult>(); Assert.NotNull(result); Assert.Equal(factory.Iam.Tenant, result.TenantId); Assert.Equal(7, Assert.Single(result.Current).Value);
    }
    [Fact]
    public async Task StaffRequestingAnotherTenantReport_IsForbidden()
    {
        var other = Guid.NewGuid(); await CaptureAsync(other, 999); using var response = await client.GetAsync(ReportRoute(other)); await ErrorAsync(response, HttpStatusCode.Forbidden, "FORBIDDEN");
    }
    [Fact]
    public async Task ExportJob_IsVisibleOnlyToRequestingAccount()
    {
        await CaptureAsync(factory.Iam.Tenant, 7); using var response = await ExportAsync(); Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()); var id = body.RootElement.GetProperty("id").GetGuid();
        factory.Iam.Account = Guid.NewGuid(); Authenticate();
        using var status = await client.GetAsync($"/api/insights/tenants/{factory.Iam.Tenant}/report-exports/{id}"); await ErrorAsync(status, HttpStatusCode.NotFound, "EXPORT_NOT_FOUND");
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
