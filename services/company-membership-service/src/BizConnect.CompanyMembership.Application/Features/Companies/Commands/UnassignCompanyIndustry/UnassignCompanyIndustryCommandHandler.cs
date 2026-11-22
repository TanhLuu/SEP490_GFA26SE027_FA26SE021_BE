using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.UnassignCompanyIndustry;
public sealed class UnassignCompanyIndustryCommandHandler(CompanyProfileActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : IRequestHandler<UnassignCompanyIndustryCommand, bool>
{
    public Task<bool> Handle(UnassignCompanyIndustryCommand request, CancellationToken cancellationToken)
    {
        var companyId = request.CompanyId;
        var industryId = request.IndustryId;
        var input = request.Input;
        var ct = cancellationToken;
        return actions.WriteAsync(companyId, input.Version, async () =>
        {
            store.Remove(CompanyProfileActions.Found(await store.FindAsync<CompanyIndustry>(x => x.CompanyId == companyId && x.IndustryId == industryId, ct)));
            var industry = await store.FindAsync<Industry>(x => x.IndustryId == industryId, ct);
            ProfileHistory.Record(store, companyId, "INDUSTRY", industry?.Name ?? industryId.ToString(), null, ProfileChangeSource.OWNER_EDIT, null, actor.AccountId, clock.GetUtcNow());
            return true;
        }, ct);
    }
}
