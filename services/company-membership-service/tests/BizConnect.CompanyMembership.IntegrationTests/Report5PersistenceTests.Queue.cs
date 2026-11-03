using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Messaging;
using BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;
public sealed partial class Report5PersistenceTests
{
    [Fact, Trait("Category", "CleanupRegression")]
    public async Task Verification_query_prioritizes_oldest_submitted_cases_before_paging()
    {
        var now = DateTimeOffset.UtcNow;
        var prefix = "cleanup-" + Guid.NewGuid().ToString("N");
        var rows = new List<CompanyVerificationCase>();
        await using (var db = fixture.Open())
        {
            foreach (var(status, days)in new[]
            {
                (VerificationCaseStatus.AWAITING_OWNER, 0),
                (VerificationCaseStatus.SUBMITTED, 1),
                (VerificationCaseStatus.UNDER_REVIEW, 2),
            }

            )
            {
                var company = new Company
                {
                    CompanyId = Guid.NewGuid(),
                    TaxId = Random.Shared.NextInt64(1000000000, 9999999999).ToString(),
                    DisplayName = prefix + days,
                    LegalName = prefix + days,
                    Status = CompanyStatus.ACTIVE,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                var item = new CompanyVerificationCase
                {
                    CaseId = Guid.NewGuid(),
                    CompanyId = company.CompanyId,
                    Kind = VerificationCaseKind.CHANGE_REQUEST,
                    Status = status,
                    Reason = "Integration queue regression",
                    CreatedAt = now.AddDays(-3),
                    UpdatedAt = now.AddDays(-days),
                    SubmittedAt = days == 0 ? null : now.AddDays(-days),
                };
                db.AddRange(company, item);
                rows.Add(item);
            }

            await db.SaveChangesAsync();
        }

        await using var read = fixture.Open();
        var result = await new VerificationStore(read, new CompanyStore(read)).VerificationCasesAsync(null, null, false, prefix, now, 1, 2, default);
        Assert.Equal(new[] { rows[2].CaseId, rows[1].CaseId }, result.Items.Select(item => item.CaseId));
        Assert.Equal(3, result.Total);
    }
}
