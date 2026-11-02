using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.AssignCompanyIndustry;
public sealed class AssignCompanyIndustryCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyDirectoryStore directoryStore, MediatR.ISender mediator, ICompanyRepresentativeLookup? representatives = null) : CompanyProfileContext(store, actor, clock, directoryStore, mediator, representatives), IRequestHandler<AssignCompanyIndustryCommand, CompanyIndustry>
{
    public Task<CompanyIndustry> Handle(AssignCompanyIndustryCommand request, CancellationToken cancellationToken)
    {
        var companyId = request.CompanyId;
        var industryId = request.IndustryId;
        var input = request.Input;
        var ct = cancellationToken;
        return WriteAsync(companyId, input.Version, async () =>
        {
            var industry = Found(await store.FindAsync<Industry>(x => x.IndustryId == industryId, ct));
            var row = await store.FindAsync<CompanyIndustry>(x => x.CompanyId == companyId && x.IndustryId == industryId, ct);
            Rules.Require(row is not null || industry.Status == ActiveStatus.ACTIVE, 409, "INDUSTRY_NOT_ACTIVE");
            if (row is null)
            {
                row = new CompanyIndustry
                {
                    CompanyId = companyId,
                    IndustryId = industryId
                };
                store.Add(row);
                ProfileHistory.Record(store, companyId, "INDUSTRY", null, industry.Name, ProfileChangeSource.OWNER_EDIT, null, actor.AccountId, clock.GetUtcNow());
            }

            return row;
        }, ct, industryCatalog: true);
    }
}
