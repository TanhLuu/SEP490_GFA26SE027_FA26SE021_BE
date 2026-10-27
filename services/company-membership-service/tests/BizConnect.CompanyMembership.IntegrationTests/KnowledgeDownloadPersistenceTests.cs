using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.API.Controllers;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Infrastructure.Business;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

public sealed class KnowledgeDownloadPersistenceTests
{
    [LocalPostgresFact]
    public async Task OriginalBytesSurvivePersistenceAndDownloadIsAttachmentScopedToTheAssociation()
    {
        var config = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("BIZCONNECT_LOCAL_PACKAGE_TEST_CONNECTION"));
        if (config.Host is not ("localhost" or "127.0.0.1") || config.Database != "company_membership_db" || config.SearchPath != "public")
            throw new InvalidOperationException("Only the existing local Company database is allowed for rollback tests.");
        config.IncludeErrorDetail = false;
        await using var db = new CompanyMembershipDbContext(new DbContextOptionsBuilder<CompanyMembershipDbContext>().UseNpgsql(config.ConnectionString).Options);
        var tenant = Guid.NewGuid(); var id = Guid.NewGuid(); byte[] original = [0xff, 0xfe, 80, 75, 3, 4, 0, 255];
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            db.Add(new AssociationKnowledgeDocument
            {
                DocumentId = id, TenantId = tenant, Title = "Original download rollback test", OriginalFileName = "Quy chế hiệp hội.docx",
                OriginalFileContent = original, SourceVersion = 1, Status = KnowledgeDocumentStatus.ACTIVE, UploadedBy = Guid.NewGuid(),
                CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync(); db.ChangeTracker.Clear();
            var store = new CompanyStore(db);
            Assert.True(Assert.Single(await store.KnowledgeDocumentsAsync(tenant, default)).HasOriginalFile);
            Assert.Empty(db.ChangeTracker.Entries()); // Metadata query is not tracking/loading a blob entity.
            var service = new AssociationKnowledgeService(store, new Actor(tenant), new Client(),
                new(10485760, 1, [".txt", ".docx"], 100, TimeSpan.FromMinutes(3), 15), TimeProvider.System);
            var controller = new AssociationKnowledgeController(service)
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
            };
            var file = Assert.IsType<FileContentResult>(await controller.Download(id, tenant, default));
            Assert.Equal(original, file.FileContents);
            Assert.Equal("Quy chế hiệp hội.docx", file.FileDownloadName);
            Assert.Equal("application/vnd.openxmlformats-officedocument.wordprocessingml.document", file.ContentType);
            Assert.Equal("nosniff", controller.Response.Headers["X-Content-Type-Options"].ToString());
            Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(() => service.DownloadAsync(Guid.NewGuid(), id, default))).Status);
            await transaction.RollbackAsync();
        }
        Assert.False(await db.AssociationKnowledgeDocuments.AsNoTracking().AnyAsync(x => x.DocumentId == id));
    }
    private sealed class Actor(Guid tenant) : IBusinessActor
    {
        public Guid AccountId { get; } = Guid.NewGuid();
        public Task AssociationAsync(Guid id, CancellationToken ct)
        {
            Rules.Require(id == tenant, 403, "SYSTEM_ROLE_SCOPE_REQUIRED"); return Task.CompletedTask;
        }
        public Task ApplicantAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task OwnerAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task SuperAdminAsync(CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class Client : IAiKnowledgeClient
    {
        public Task<KnowledgeIngestResult> UploadAsync(Guid t, Guid d, int v, string title, string name, string type, Stream stream, CancellationToken ct) => throw new NotSupportedException();
        public Task SetActiveAsync(Guid t, Guid d, int v, bool active, CancellationToken ct) => throw new NotSupportedException();
        public Task PurgeAsync(Guid t, Guid d, CancellationToken ct) => throw new NotSupportedException();
    }
}
