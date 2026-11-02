using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustryDelete;
public sealed class IndustryDeleteCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyQueryStore queries, MediatR.ISender mediator, BizConnect.Caching.IReadCache? cache = null) : IndustryCatalogContext(store, actor, clock, queries, mediator, cache), IRequestHandler<IndustryDeleteCommand>
{
    public async Task Handle(IndustryDeleteCommand request, CancellationToken ct)
    {
        var id = request.id;
        await actor.SuperAdminAsync(ct);
        await store.SerializedAsync(LockId, async () =>
        {
            var item = await FindAsync(id, ct);
            Rules.Require(await queries.CountAsync<CompanyIndustry>(x => x.IndustryId == id, ct) == 0, 409, "INDUSTRY_IN_USE");
            store.Remove(item);
            await store.SaveAsync(ct);
            return true;
        }, ct);
    }
}
