using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Business;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.Protection;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

/// <summary>Verification cases against real PostgreSQL: proposed personal data is encrypted, an approval rewrites the
/// company (and its tax id blind index) with an append-only history, and one open case per kind is a database rule.</summary>
[Collection("PostgreSQL")]
public sealed class CompanyVerificationPostgresTests(PostgreSqlFixture fixture)
{
    private const string Certificate = "BUSINESS_REGISTRATION_CERTIFICATE";
    private static string TaxId() => Random.Shared.NextInt64(1_000_000_000, 9_999_999_999).ToString();

    [Fact]
    public async Task Approved_change_is_encrypted_applied_recorded_and_searchable()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var oldTax = TaxId(); var newTax = TaxId();
        var company = new Company { CompanyId = Guid.NewGuid(), TaxId = oldTax, LegalName = "Công ty Cũ", DisplayName = "Tên Cũ",
            Email = "cu@congty.example.test", Phone = "0901234567", Address = "Địa chỉ trụ sở cũ", FoundedDate = new DateOnly(2015, 5, 1),
            Description = "Mô tả doanh nghiệp", Status = CompanyStatus.ACTIVE, VerifiedAt = DateTimeOffset.UtcNow,
            CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };
        await using (var db = database.OpenContext())
        {
            db.Add(company); // The certificate document type is seeded by the migrations.
            await db.SaveChangesAsync();
        }

        Guid caseId;
        await using (var db = database.OpenContext())
        {
            var service = Service(db);
            var view = await service.CreateChangeRequestAsync(company.CompanyId, new ChangeRequestInput { Reason = "Sửa mã số thuế và email",
                TaxId = newTax, Email = "moi@congty.example.test", Phone = "0912345678" }, default);
            caseId = view.Case.CaseId;
            await service.UploadAsync(company.CompanyId, caseId, view.Case.Version, Certificate, "gcn.pdf", "application/pdf", new MemoryStream([1]), default);
        }
        // Proposed personal data never reaches the database in clear text.
        var proposed = Assert.Single(await database.StringsAsync(
            $"SELECT proposed_tax_id || '|' || proposed_email || '|' || proposed_phone FROM public.\"CompanyVerificationCase\" WHERE case_id = '{caseId}'"));
        Assert.All(proposed.Split('|'), value => Assert.StartsWith(PersonalDataProtector.Prefix, value));
        Assert.DoesNotContain(newTax, proposed);

        await using (var db = database.OpenContext())
        {
            var service = Service(db);
            var item = await db.Set<CompanyVerificationCase>().AsNoTracking().SingleAsync(x => x.CaseId == caseId);
            await service.SubmitAsync(company.CompanyId, caseId, new VersionCommand { Version = item.Version }, default);
            // The queue finds the case by the company's exact (encrypted) tax id and by its name; a part of the tax id finds nothing.
            var queue = new CompanyStore(db);
            Assert.Equal(caseId, Assert.Single((await queue.VerificationCasesAsync(null, null, false, oldTax, DateTimeOffset.UtcNow, 1, 20, default)).Items).CaseId);
            Assert.Equal(caseId, Assert.Single((await queue.VerificationCasesAsync(null, null, false, "tên cũ", DateTimeOffset.UtcNow, 1, 20, default)).Items).CaseId);
            Assert.Empty((await queue.VerificationCasesAsync(null, null, false, oldTax[..5], DateTimeOffset.UtcNow, 1, 20, default)).Items);
            // The review queue lists the submitted case with the fields it asks to change.
            var waiting = Assert.Single((await queue.VerificationCasesAsync(null, null, false, null, DateTimeOffset.UtcNow, 1, 20, default,
                review: true)).Items);
            Assert.Equal(["taxId", "email", "phone"], waiting.ProposedFields);
            item = await db.Set<CompanyVerificationCase>().AsNoTracking().SingleAsync(x => x.CaseId == caseId);
            await service.ApproveAsync(caseId, new VerificationDecisionInput { Version = item.Version }, default);
        }

        await using (var db = database.OpenContext())
        {
            var saved = await db.Set<Company>().AsNoTracking().SingleAsync(x => x.CompanyId == company.CompanyId);
            Assert.Equal((newTax, "moi@congty.example.test", "0912345678"), (saved.TaxId, saved.Email, saved.Phone));
            var store = new CompanyStore(db);
            Assert.True(await store.TaxIdInUseAsync(newTax, null, default));   // The blind index follows the approved tax id.
            Assert.False(await store.TaxIdInUseAsync(oldTax, null, default));
            var history = await db.Set<CompanyProfileChange>().AsNoTracking().Where(x => x.CompanyId == company.CompanyId).ToListAsync();
            Assert.Equal(new[] { "EMAIL", "PHONE", "TAX_ID" }, history.Select(x => x.Field).Order());
            Assert.Equal(oldTax, history.Single(x => x.Field == "TAX_ID").OldValue);
        }
        var storedHistory = await database.StringsAsync("SELECT old_value FROM public.\"CompanyProfileChange\" WHERE field = 'TAX_ID'");
        Assert.StartsWith(PersonalDataProtector.Prefix, Assert.Single(storedHistory));
    }

    [Fact]
    public async Task History_is_append_only_and_one_open_case_per_kind_is_enforced_by_the_database()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var company = new Company { CompanyId = Guid.NewGuid(), TaxId = TaxId(), LegalName = "Công ty", DisplayName = "Công ty", Status = CompanyStatus.ACTIVE,
            VerifiedAt = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };
        await using (var db = database.OpenContext())
        {
            db.Add(company);
            db.Add(new CompanyProfileChange { ChangeId = Guid.NewGuid(), CompanyId = company.CompanyId, Field = "DESCRIPTION", NewValue = "x",
                Source = ProfileChangeSource.OWNER_EDIT, ChangedByAccountId = Guid.NewGuid(), ChangedAt = DateTimeOffset.UtcNow });
            db.Add(Case(company.CompanyId));
            await db.SaveChangesAsync();
        }
        foreach (var sql in new[] { "UPDATE public.\"CompanyProfileChange\" SET field = 'X'", "DELETE FROM public.\"CompanyProfileChange\"",
            "TRUNCATE public.\"CompanyProfileChange\"" })
        {
            await using var db = database.OpenContext();
            var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql));
            Assert.Equal("55000", error.SqlState);
        }
        await using (var db = database.OpenContext())
        {
            db.Add(Case(company.CompanyId));
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal("UX_CompanyVerificationCase_open", Assert.IsType<PostgresException>(error.InnerException).ConstraintName);
        }
        // A closed case no longer blocks a new one.
        await database.ScalarAsync<long>("WITH done AS (UPDATE public.\"CompanyVerificationCase\" SET status = 'REJECTED' RETURNING 1) SELECT count(*) FROM done");
        await using (var db = database.OpenContext()) { db.Add(Case(company.CompanyId)); await db.SaveChangesAsync(); }
    }

    private static CompanyVerificationCase Case(Guid companyId) => new()
    {
        CaseId = Guid.NewGuid(), CompanyId = companyId, Kind = VerificationCaseKind.CHANGE_REQUEST, Status = VerificationCaseStatus.SUBMITTED,
        Reason = "Đổi tên hiển thị", ProposedDisplayName = "Tên mới", OpenedByAccountId = Guid.NewGuid(),
        CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
    };

    private static CompanyVerificationService Service(CompanyMembershipDbContext db)
    {
        var store = new CompanyStore(db);
        var actor = new Actor();
        var suspensions = new CompanySuspensionService(store, actor, TimeProvider.System,
            new BillingInvoiceStatusHandler(store, TimeProvider.System, new NoBilling()));
        return new CompanyVerificationService(store, actor, TimeProvider.System, new Storage(), suspensions);
    }

    private sealed class Actor : IBusinessActor
    {
        public Guid AccountId { get; } = Guid.NewGuid();
        public Task ApplicantAsync(CancellationToken ct) => Task.CompletedTask;
        public Task SuperAdminAsync(CancellationToken ct) => Task.CompletedTask;
        public Task OwnerAsync(Guid companyId, CancellationToken ct) => Task.CompletedTask;
        public Task AssociationAsync(Guid tenantId, CancellationToken ct) => Task.CompletedTask;
    }
    private sealed class Storage : IDocumentStorage
    {
        public Task<StoredDocument> PutAsync(string kind, Guid id, Stream content, string contentType, CancellationToken ct) =>
            Task.FromResult(new StoredDocument($"{kind}-{id:N}-{Guid.NewGuid():N}.bin", contentType, new string('a', 64)));
        public Task<DocumentDownload> ReadAsync(string kind, Guid id, string key, string checksum, string fileName, CancellationToken ct) =>
            Task.FromResult(new DocumentDownload([1], "application/pdf", fileName));
        public Task DeleteAsync(string kind, Guid id, string key, CancellationToken ct) => Task.CompletedTask;
    }
    private sealed class NoBilling : IBillingMembershipFeeClient
    {
        public Task<BillingInvoiceReference> CreateAsync(MembershipFeeInvoiceRequestV1 request, CancellationToken ct) => throw new NotSupportedException();
        public Task<BillingInvoiceReference?> FindBySourceAsync(Guid tenantId, Guid obligationId, CancellationToken ct) => throw new NotSupportedException();
    }
}
