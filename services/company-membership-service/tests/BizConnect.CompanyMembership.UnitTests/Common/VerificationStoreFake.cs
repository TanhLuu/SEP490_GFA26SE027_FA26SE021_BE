using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.UnitTests.Common;
public sealed class FakeVerifications(FakeCompanyStore store) : IVerificationStore
{
    public int Reads { get; private set; }
    public Task<VerificationCasePage> VerificationCasesAsync(VerificationCaseKind? kind,VerificationCaseStatus? status,bool overdue,string? search,DateTimeOffset now,int page,int size,CancellationToken ct,Guid? companyId=null,bool review=false,DateTimeOffset? submittedBefore=null)
    {
        Reads++;
        var rows=(from v in store.Rows<CompanyVerificationCase>() join c in store.Rows<Company>() on v.CompanyId equals c.CompanyId
          where (kind==null || v.Kind==kind) && (companyId==null || v.CompanyId==companyId) && (status!=null ? v.Status==status : companyId!=null || CompanyVerificationRules.IsOpen(v.Status)) && (!overdue || CompanyVerificationRules.Overdue(v,now)) && (!review || CompanyVerificationRules.AwaitingReview.Contains(v.Status)) && (submittedBefore==null || v.Status==VerificationCaseStatus.SUBMITTED && v.SubmittedAt<submittedBefore) && (string.IsNullOrWhiteSpace(search) || c.TaxId==search || c.LegalName.Contains(search,StringComparison.OrdinalIgnoreCase) || c.DisplayName.Contains(search,StringComparison.OrdinalIgnoreCase))
          orderby CompanyVerificationRules.AwaitingReview.Contains(v.Status) ? 0 : 1,CompanyVerificationRules.AwaitingReview.Contains(v.Status) ? v.SubmittedAt : null,v.UpdatedAt descending,v.CaseId
          select new VerificationCaseItem(v.CaseId,v.CompanyId,c.DisplayName,c.LegalName,v.Kind,v.Status,v.Severity,v.DueAt,CompanyVerificationRules.Overdue(v,now),v.SubmittedAt,v.CreatedAt,v.UpdatedAt,CompanyVerificationRules.ProposedFields(v))).ToArray();
        return Task.FromResult(new VerificationCasePage(rows.Skip((page-1)*size).Take(size).ToArray(),page,size,rows.Length));
    }
}
