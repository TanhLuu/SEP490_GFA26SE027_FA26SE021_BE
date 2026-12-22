using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.UnitTests.Common;
public sealed class FakeRegistrations(FakeCompanyStore store) : IRegistrationStore
{
    public List<(Guid Account,BusinessRegistrationStatus? Status,int Page,int Size)> OwnCalls { get; } = [];
    public Exception? Failure { get; set; }
    public Task<bool> TaxIdInUseAsync(string tax,Guid? except,CancellationToken ct) { if(Failure is not null) throw Failure; return Task.FromResult(store.Rows<Company>().Any(c=>c.TaxId==tax.Trim() && c.TaxIdReserved && c.CompanyId!=except)); }
    public Task<RegistrationPage> RegistrationsAsync(BusinessRegistrationStatus? status,string? search,int page,int size,CancellationToken ct,DateTimeOffset? submittedBefore=null)
    {
        if(Failure is not null) throw Failure;
        var rows=(from r in store.Rows<BusinessRegistration>() join c in store.Rows<Company>() on r.CompanyId equals c.CompanyId
            let last=store.Rows<BusinessRegistrationHistory>().Where(h=>h.RegistrationId==r.RegistrationId && h.ToStatus==BusinessRegistrationStatus.SUBMITTED).Max(h=>(DateTimeOffset?)h.ChangedAt) ?? r.SubmittedAt
            where (submittedBefore is null || r.Status==BusinessRegistrationStatus.SUBMITTED && last<submittedBefore) && (status is null ? !string.IsNullOrWhiteSpace(search) || r.Status is BusinessRegistrationStatus.SUBMITTED or BusinessRegistrationStatus.NEED_MORE_INFO : r.Status==status) && (string.IsNullOrWhiteSpace(search) || c.TaxId==search.Trim() || c.LegalName.Contains(search) || c.DisplayName.Contains(search))
            orderby r.Status==BusinessRegistrationStatus.SUBMITTED ? 0 : 1,r.Status==BusinessRegistrationStatus.SUBMITTED ? last : null,r.CreatedAt descending,r.RegistrationId select new RegistrationItem(r.RegistrationId,c.CompanyId,c.LegalName,c.DisplayName,c.TaxId,r.Status,r.SubmittedAt,r.CreatedAt,last)).ToArray();
        return Task.FromResult(new RegistrationPage(rows.Skip((page-1)*size).Take(size).ToArray(),page,size,rows.Length));
    }
    public Task<MyRegistrationPage> MyRegistrationsAsync(Guid account,BusinessRegistrationStatus? status,int page,int size,CancellationToken ct)
    {
        OwnCalls.Add((account,status,page,size)); if(Failure is not null) throw Failure;
        var rows=(from r in store.Rows<BusinessRegistration>() join c in store.Rows<Company>() on r.CompanyId equals c.CompanyId
            where r.ApplicantAccountId==account && (status is null || r.Status==status) orderby r.CreatedAt descending,r.RegistrationId
            select new MyRegistrationItem(r.RegistrationId,c.CompanyId,r.Status,c.TaxId,c.LegalName,c.DisplayName,r.DecisionReason,r.SubmittedAt,r.ReviewedAt,r.CreatedAt,r.UpdatedAt,r.Version)).ToArray();
        return Task.FromResult(new MyRegistrationPage(rows.Skip((page-1)*size).Take(size).ToArray(),page,size,rows.Length));
    }
}
