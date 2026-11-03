using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.CountVerificationCases;
public sealed class CountVerificationCasesQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : IRequestHandler<CountVerificationCasesQuery, VerificationQueueCounts>
{
    public async Task<VerificationQueueCounts> Handle(CountVerificationCasesQuery request, CancellationToken ct)
    {
        await actor.SuperAdminAsync(ct);
        var open = await store.ListAsync<CompanyVerificationCase>(x => x.Status == VerificationCaseStatus.AWAITING_OWNER || x.Status == VerificationCaseStatus.SUBMITTED || x.Status == VerificationCaseStatus.UNDER_REVIEW, ct);
        var now = clock.GetUtcNow();
        return new(open.Count(x => x.Status == VerificationCaseStatus.SUBMITTED), open.Count(x => x.Status == VerificationCaseStatus.UNDER_REVIEW), open.Count(x => x.Status == VerificationCaseStatus.AWAITING_OWNER), open.Count(x => CompanyVerificationRules.Overdue(x, now)));
    }
}
