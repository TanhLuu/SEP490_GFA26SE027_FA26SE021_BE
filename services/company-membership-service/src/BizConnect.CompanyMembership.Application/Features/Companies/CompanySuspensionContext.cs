using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies;
public abstract class CompanySuspensionContext(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MediatR.ISender billing, MediatR.ISender mediator)
{
    protected readonly ICompanyDataStore store = store;
    protected readonly IBusinessActor actor = actor;
    protected readonly TimeProvider clock = clock;
    protected readonly MediatR.ISender billing = billing;
    protected readonly MediatR.ISender mediator = mediator;
    protected static string Reason(string? value)
    {
        Rules.Require(!string.IsNullOrWhiteSpace(value) && value.Trim().Length <= 500 && !value.Any(char.IsControl), 400, "COMPANY_STATUS_REASON_REQUIRED");
        return value!.Trim();
    }

    protected async Task<Company> LoadAsync(Guid companyId, VersionCommand input, CancellationToken ct)
    {
        var company = await store.FindAsync<Company>(x => x.CompanyId == companyId && x.VerifiedAt != null, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
        Rules.Version(company.Version, input.Version);
        return company;
    }

    protected void Apply(Company company, CompanyStatus status, string reason)
    {
        var now = clock.GetUtcNow();
        company.Status = status;
        company.StatusReason = reason;
        company.StatusChangedAt = company.UpdatedAt = now;
        company.StatusChangedByAccountId = actor.AccountId;
        store.Touch(company);
        store.Add(MembershipNotifications.CompanyStatus(company, now));
    }
}
