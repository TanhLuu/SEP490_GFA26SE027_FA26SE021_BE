using System.Net;
using System.Net.Http.Json;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.IntegrationTests.Common;
using BizConnect.PlatformTenant.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests.Features.LegalVerification;

[Trait("Flow", "MF01")]
public sealed class LegalRejectionTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task RejectingAnEnforcedRequest_ClosesItAndOpensOneRemediationRequestInOneTransaction()
    {
        var tenant = await SeedTenantAsync();
        var verificationId = Guid.NewGuid();
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var now = DateTimeOffset.UtcNow;
            db.AssociationVerifications.Add(new AssociationVerification { VerificationId = verificationId, TenantId = tenant.TenantId,
                Kind = AssociationVerificationKind.REVERIFICATION, Status = AssociationVerificationStatus.SUBMITTED,
                Severity = AssociationVerificationSeverity.SUSPEND, RequestedDocumentTypes = ["ESTABLISHMENT"], Reason = "Quyết định thành lập",
                DueAt = now.AddDays(3), SubmittedAt = now.AddMinutes(-5), CreatedAt = now.AddDays(-10), UpdatedAt = now.AddMinutes(-5), Version = 2 });
            await db.SaveChangesAsync();
        }

        Authenticate(superAdmin: true);
        var response = await Client.PostAsJsonAsync($"/api/admin/association-verifications/{verificationId}/reject",
            new { version = 2, reason = "Tệp nộp không phải quyết định thành lập" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var read = Factory.Services.CreateScope();
        var check = read.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var cases = await check.AssociationVerifications.AsNoTracking().Where(x => x.TenantId == tenant.TenantId).ToListAsync();
        Assert.Equal(2, cases.Count);
        Assert.Equal(AssociationVerificationStatus.REJECTED, cases.Single(x => x.VerificationId == verificationId).Status);
        var next = cases.Single(x => x.VerificationId != verificationId);
        Assert.Equal((AssociationVerificationStatus.DRAFT, AssociationVerificationSeverity.SUSPEND, true),
            (next.Status, next.Severity, next.SuspendedByCase));
        Assert.Equal(TenantStatus.SUSPENDED, (await check.Tenants.AsNoTracking().SingleAsync(x => x.TenantId == tenant.TenantId)).Status);
    }
}
