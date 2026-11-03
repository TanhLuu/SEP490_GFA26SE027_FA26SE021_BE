using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.UnassignCompanyIndustry;
public sealed class UnassignCompanyIndustryCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyDirectoryStore directoryStore, MediatR.ISender mediator, ICompanyRepresentativeLookup? representatives = null) : CompanyProfileContext(store, actor, clock, directoryStore, mediator, representatives), IRequestHandler<UnassignCompanyIndustryCommand, bool>
{
    public Task<bool> Handle(UnassignCompanyIndustryCommand request, CancellationToken cancellationToken)
    {
        var companyId = request.CompanyId;
        var industryId = request.IndustryId;
        var input = request.Input;
        var ct = cancellationToken;
        return WriteAsync(companyId, input.Version, async () =>
        {
            store.Remove(Found(await store.FindAsync<CompanyIndustry>(x => x.CompanyId == companyId && x.IndustryId == industryId, ct)));
            var industry = await store.FindAsync<Industry>(x => x.IndustryId == industryId, ct);
            ProfileHistory.Record(store, companyId, "INDUSTRY", industry?.Name ?? industryId.ToString(), null, ProfileChangeSource.OWNER_EDIT, null, actor.AccountId, clock.GetUtcNow());
            return true;
        }, ct);
    }
}
