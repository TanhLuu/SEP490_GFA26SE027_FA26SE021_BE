using System.Net;
using System.Net.Http.Json;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.CompanyMembership.IntegrationTests.Common;
using BizConnect.CompanyMembership.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests.Features.Verification;

[Trait("Flow", "MF02")]
public sealed class VerificationRejectionTests(PostgreSqlFixture fixture) : CompanyMembershipTestBase(fixture)
{
    [Fact]
    public async Task RejectingAnEnforcedRequest_ClosesItAndOpensOneRemediationRequestInOneTransaction()
    {
        var companyId = Guid.NewGuid();
        var company = await SeedCompanyAsync(companyId);
        var caseId = Guid.NewGuid();
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>();
            await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.tenant_scope', 'system', false);");
            var stored = await db.Companies.SingleAsync(x => x.CompanyId == companyId);
            stored.VerifiedAt = DateTimeOffset.UtcNow.AddDays(-30);
            var now = DateTimeOffset.UtcNow;
            db.Add(new CompanyVerificationCase { CaseId = caseId, CompanyId = companyId, Kind = VerificationCaseKind.REVERIFICATION,
                Status = VerificationCaseStatus.SUBMITTED, Severity = VerificationSeverity.SUSPEND, Reason = "Giấy phép kinh doanh",
                RequestedDocumentTypes = ["BUSINESS_REGISTRATION_CERTIFICATE"], DueAt = now.AddDays(3), OpenedByAccountId = Guid.Empty, SubmittedAt = now.AddMinutes(-5),
                CreatedAt = now.AddDays(-10), UpdatedAt = now.AddMinutes(-5) });
            await db.SaveChangesAsync();
        }

        AuthenticateAs(TestIamIdentity.Register(new(Guid.NewGuid(), true),
            (type, id) => new(type, id, type == "PLATFORM" ? [new("SUPER_ADMIN", "SYSTEM")] : [])));
        var version = await VersionAsync(caseId);
        var response = await Client.PostAsJsonAsync($"/api/admin/verification-cases/{caseId}/reject",
            new { version, reason = "Tệp nộp không phải giấy phép kinh doanh" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var read = Factory.Services.CreateScope();
        var check = read.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>();
        await check.Database.ExecuteSqlRawAsync("SELECT set_config('app.tenant_scope', 'system', false);");
        var cases = await check.Set<CompanyVerificationCase>().AsNoTracking().Where(x => x.CompanyId == companyId).ToListAsync();
        Assert.Equal(2, cases.Count);
        Assert.Equal(VerificationCaseStatus.REJECTED, cases.Single(x => x.CaseId == caseId).Status);
        var next = cases.Single(x => x.CaseId != caseId);
        Assert.Equal((VerificationCaseStatus.AWAITING_OWNER, VerificationSeverity.SUSPEND, true, Guid.Empty),
            (next.Status, next.Severity, next.SuspendedByCase, next.OpenedByAccountId));
        Assert.Equal(CompanyStatus.SUSPENDED, (await check.Companies.AsNoTracking().SingleAsync(x => x.CompanyId == companyId)).Status);
    }

    private async Task<long> VersionAsync(Guid caseId)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.tenant_scope', 'system', false);");
        return (await db.Set<CompanyVerificationCase>().AsNoTracking().SingleAsync(x => x.CaseId == caseId)).Version;
    }
}
