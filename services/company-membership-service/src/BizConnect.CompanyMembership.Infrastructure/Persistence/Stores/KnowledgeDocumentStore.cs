using System.Data;
using System.Linq.Expressions;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Npgsql;

using BizConnect.CompanyMembership.Application.Features.Knowledge;
namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;

/// <summary>Runs in the request's association scope held by <see cref="CompanyStore"/>.</summary>
public sealed class KnowledgeDocumentStore(CompanyMembershipDbContext db, CompanyStore scope) : IKnowledgeDocumentStore
{
    public async Task<IReadOnlyList<KnowledgeDocumentView>> KnowledgeDocumentsAsync(Guid tenant, CancellationToken ct) => await scope.InTenant(tenant, async () => (IReadOnlyList<KnowledgeDocumentView>)await db.AssociationKnowledgeDocuments.AsNoTracking().Where(x => x.TenantId == tenant).Select(x => new KnowledgeDocumentView(x.DocumentId, x.TenantId, x.Title, x.OriginalFileName, x.DetectedFileType, x.CharacterCount, x.PageCount, x.SourceVersion, x.Status, x.FailureCode, x.UploadedBy, x.CreatedAt, x.UpdatedAt, x.Version, x.OriginalFileContent != null)).ToArrayAsync(ct));
}
