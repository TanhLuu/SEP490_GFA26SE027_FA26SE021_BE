using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Industries.Queries.IndustryGet;
public sealed class IndustryGetQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyQueryStore queries, MediatR.ISender mediator, BizConnect.Caching.IReadCache? cache = null) : IndustryCatalogContext(store, actor, clock, queries, mediator, cache), IRequestHandler<IndustryGetQuery, Industry>
{
    public async Task<Industry> Handle(IndustryGetQuery request, CancellationToken ct)
    {
        var id = request.id;
        await actor.SuperAdminAsync(ct);
        return await FindAsync(id, ct);
    }
}
