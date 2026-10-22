using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Business;
using BizConnect.Protection;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

/// <summary>Personal data of companies is stored encrypted; the tax id stays unique and exactly searchable through its
/// blind index; rows written before protection are read and then rewritten by the operator command.</summary>
[Collection("PostgreSQL")]
public sealed class PersonalDataPostgresTests(PostgreSqlFixture fixture)
{
    private static string TaxId() => Random.Shared.NextInt64(1_000_000_000, 9_999_999_999).ToString();

    private static Company Company(string taxId) => new()
    {
        CompanyId = Guid.NewGuid(), TaxId = taxId, LegalName = "Công ty Bảo Mật", DisplayName = "Bảo Mật", Email = "lienhe@baomat.example.test",
        Phone = "0901234567", Status = CompanyStatus.ACTIVE, VerifiedAt = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
    };

    [Fact]
    public async Task Stored_values_are_encrypted_and_tax_id_is_unique_and_exactly_searchable()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var taxId = TaxId();
        var company = Company(taxId);
        await using (var db = database.OpenContext()) { db.Add(company); await db.SaveChangesAsync(); }

        var stored = await database.StringsAsync($"SELECT tax_id || '|' || email || '|' || phone || '|' || tax_id_index FROM public.\"Company\" WHERE company_id = '{company.CompanyId}'");
        var columns = Assert.Single(stored).Split('|');
        Assert.All(columns[..3], value => Assert.StartsWith(PersonalDataProtector.Prefix, value));
        Assert.DoesNotContain(taxId, stored[0]);
        Assert.DoesNotContain("0901234567", stored[0]);
        Assert.Equal(PersonalData.Index("company.tax_id", taxId), columns[3]);

        await using (var db = database.OpenContext())
        {
            var read = await db.Set<Company>().SingleAsync(x => x.CompanyId == company.CompanyId);
            Assert.Equal((taxId, "lienhe@baomat.example.test", "0901234567"), (read.TaxId, read.Email, read.Phone));
            var store = new CompanyStore(db);
            Assert.True(await store.TaxIdInUseAsync(taxId, null, default));
            Assert.False(await store.TaxIdInUseAsync(taxId, company.CompanyId, default));
            Assert.False(await store.TaxIdInUseAsync(TaxId(), null, default));
            // The full tax id finds the company; a part of it no longer does (only its blind index is comparable).
            Assert.Single((await store.VerifiedCompaniesAsync(null, taxId, 1, 20, default)).Items);
            Assert.Empty((await store.VerifiedCompaniesAsync(null, taxId[..5], 1, 20, default)).Items);
            Assert.Single((await store.VerifiedCompaniesAsync(null, "Bảo Mật", 1, 20, default)).Items);
        }
        // The database itself rejects a second company with the same tax id.
        await using (var db = database.OpenContext())
        {
            db.Add(Company(taxId));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task Rows_written_before_protection_are_readable_and_rewritten_by_the_command()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var taxId = TaxId();
        var id = Guid.NewGuid();
        // A row as it was before this release: plaintext and no blind index.
        await database.ScalarAsync<int>($"""
            WITH inserted AS (INSERT INTO public."Company" (company_id, tax_id, legal_name, display_name, email, phone, status, created_at, updated_at, version)
            VALUES ('{id}', '{taxId}', 'Công ty Cũ', 'Cũ', 'cu@baomat.example.test', '0912345678', 'ACTIVE', now(), now(), 1) RETURNING 1) SELECT count(*)::int FROM inserted
            """);
        await using (var db = database.OpenContext())
            Assert.Equal(taxId, (await db.Set<Company>().SingleAsync(x => x.CompanyId == id)).TaxId);

        await using (var db = database.OpenContext())
        {
            var output = new StringWriter();
            Assert.Equal(0, await PersonalDataCommand.RunAsync(db, ["status"], output, default, allowEphemeralKeys: true));
            Assert.Contains("tax_id: 1 ", output.ToString());
            Assert.Equal(0, await PersonalDataCommand.RunAsync(db, ["protect"], output, default, allowEphemeralKeys: true));
            output = new StringWriter();
            await PersonalDataCommand.RunAsync(db, ["status"], output, default, allowEphemeralKeys: true);
            Assert.DoesNotContain(": 1 ", output.ToString());
        }
        var stored = Assert.Single(await database.StringsAsync($"SELECT tax_id || '|' || phone || '|' || coalesce(tax_id_index, '') FROM public.\"Company\" WHERE company_id = '{id}'")).Split('|');
        Assert.StartsWith(PersonalDataProtector.Prefix, stored[0]);
        Assert.StartsWith(PersonalDataProtector.Prefix, stored[1]);
        Assert.Equal(PersonalData.Index("company.tax_id", taxId), stored[2]);
        await using (var db = database.OpenContext())
            Assert.True(await new CompanyStore(db).TaxIdInUseAsync(taxId, null, default));
    }
}
