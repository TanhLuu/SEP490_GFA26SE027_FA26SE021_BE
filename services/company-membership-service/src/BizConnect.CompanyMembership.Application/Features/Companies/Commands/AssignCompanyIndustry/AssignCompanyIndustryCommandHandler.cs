using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.AssignCompanyIndustry;
public sealed class AssignCompanyIndustryCommandHandler(CompanyProfileActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : IRequestHandler<AssignCompanyIndustryCommand, CompanyIndustryView>
{
    public async Task<CompanyIndustryView> Handle(AssignCompanyIndustryCommand request, CancellationToken cancellationToken)
    {
        var r = await HandleCoreAsync(request, cancellationToken);
        return CompanyIndustryView.From(r);
    }

    private Task<CompanyIndustry> HandleCoreAsync(AssignCompanyIndustryCommand request, CancellationToken cancellationToken)
    {
        var companyId = request.CompanyId;
        var industryId = request.IndustryId;
        var input = request.Input;
        var ct = cancellationToken;
        return actions.WriteAsync(companyId, input.Version, async () =>
        {
            var industry = CompanyProfileActions.Found(await store.FindAsync<Industry>(x => x.IndustryId == industryId, ct));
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
