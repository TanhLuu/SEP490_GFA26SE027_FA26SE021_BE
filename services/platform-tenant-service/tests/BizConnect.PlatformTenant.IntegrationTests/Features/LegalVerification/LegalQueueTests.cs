using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.IntegrationTests.Common;
using BizConnect.PlatformTenant.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests.Features.LegalVerification;

[Trait("Flow", "MF01")]
public sealed class LegalQueueTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task QueueFiltersBeforePagingAndKeepsTiedRowsBeyondTheOldLimit()
    {
        var tenant = await SeedTenantAsync();
        var now = DateTimeOffset.UtcNow;
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        for (var i = 0; i < 202; i++)
            db.AssociationVerifications.Add(new AssociationVerification
            {
                VerificationId = Guid.NewGuid(), TenantId = tenant.TenantId, Kind = AssociationVerificationKind.REVERIFICATION,
                Status = i == 201 ? AssociationVerificationStatus.SUBMITTED : AssociationVerificationStatus.APPROVED,
                Severity = AssociationVerificationSeverity.NOTICE, RequestedDocumentTypes = ["ESTABLISHMENT"],
                Reason = "Verification", DueAt = now.AddDays(3), SubmittedAt = now, CreatedAt = now, UpdatedAt = now, Version = 2
            });
        await db.SaveChangesAsync();
        Authenticate(superAdmin: true);
        const string url = "/api/admin/association-verifications";
        var ids = new HashSet<Guid>();
        for (var page = 1; page <= 3; page++)
        {
            var result = await Client.GetFromJsonAsync<JsonElement>($"{url}?status=APPROVED&page={page}&pageSize=100");
            Assert.Equal(201, result.GetProperty("totalCount").GetInt32());
            Assert.Equal(3, result.GetProperty("totalPages").GetInt32());
            Assert.Equal(page, result.GetProperty("page").GetInt32());
            foreach (var row in result.GetProperty("items").EnumerateArray())
                Assert.True(ids.Add(row.GetProperty("verificationId").GetGuid()));
        }
        Assert.Equal(201, ids.Count);
        var all = await Client.GetFromJsonAsync<JsonElement>($"{url}?status=ALL");
        Assert.Equal(202, all.GetProperty("totalCount").GetInt32());
        Assert.Equal(20, all.GetProperty("items").GetArrayLength());
        var submitted = await Client.GetFromJsonAsync<JsonElement>(url);
        Assert.Equal(1, submitted.GetProperty("totalCount").GetInt32());
        var due = await Client.GetFromJsonAsync<JsonElement>($"{url}?status=OPEN&dueBy={now:yyyy-MM-dd}");
        Assert.Equal(0, due.GetProperty("totalCount").GetInt32());
        await AssertErrorAsync(await Client.GetAsync($"{url}?pageSize=101"), System.Net.HttpStatusCode.BadRequest, "INVALID_PAGE");
    }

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
        var reader = read.ServiceProvider.GetRequiredService<IAssociationVerificationReader>();
        var (rows, _) = await reader.QueueAsync([AssociationVerificationStatus.SUBMITTED], null, 1, 100, default);

        Assert.Equal(4, Assert.Single(rows, x => x.Verification.VerificationId == verificationId).DocumentCount);
    }
}
