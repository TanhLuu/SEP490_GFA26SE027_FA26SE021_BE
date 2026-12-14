using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.IntegrationTests.Common;
using BizConnect.PlatformTenant.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests.Features.LegalVerification;

public sealed class LegalQueueTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task TheQueueCountsOnlyFilesStillInTheDossier()
    {
        var tenant = await SeedTenantAsync();
        var verificationId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            db.AssociationVerifications.Add(new AssociationVerification { VerificationId = verificationId, TenantId = tenant.TenantId,
                Kind = AssociationVerificationKind.REVERIFICATION, Status = AssociationVerificationStatus.SUBMITTED, Severity = AssociationVerificationSeverity.NOTICE,
                RequestedDocumentTypes = ["ESTABLISHMENT"], Reason = "Quyết định thành lập", DueAt = now.AddDays(3),
                SubmittedAt = now.AddMinutes(-5), CreatedAt = now.AddDays(-10), UpdatedAt = now.AddMinutes(-5), Version = 2 });
            // Five files were reviewed; the association removed two and added one, so four are in the dossier.
            for (var i = 0; i < 6; i++)
                db.AssociationVerificationDocuments.Add(new AssociationVerificationDocument { DocumentId = Guid.NewGuid(), VerificationId = verificationId,
                    DocumentTypeCode = "ESTABLISHMENT", DocumentTypeName = "Quyết định thành lập", Required = true, FileName = $"file-{i}.pdf",
                    ContentType = "application/pdf", ObjectKey = $"legal/{verificationId:N}/{i}", ChecksumSha256 = new string('a', 64), Size = 2048,
                    UploadedByAccountId = Guid.NewGuid(), UploadedAt = now.AddDays(-1).AddMinutes(i), RemovedAt = i < 2 ? now.AddMinutes(-10) : null });
            await db.SaveChangesAsync();
        }

        using var read = Factory.Services.CreateScope();
        var rows = await read.ServiceProvider.GetRequiredService<IAssociationVerificationReader>().QueueAsync([AssociationVerificationStatus.SUBMITTED], default);

        Assert.Equal(4, Assert.Single(rows, x => x.Verification.VerificationId == verificationId).DocumentCount);
    }
}
