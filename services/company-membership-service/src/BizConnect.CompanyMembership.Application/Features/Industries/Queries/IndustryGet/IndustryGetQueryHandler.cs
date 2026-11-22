using BizConnect.CompanyMembership.Domain.Entities;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Industries;
namespace BizConnect.CompanyMembership.Application.Features.Industries.Queries.IndustryGet;
public sealed class IndustryGetQueryHandler(IndustryCatalogActions actions, IBusinessActor actor) : IRequestHandler<IndustryGetQuery, IndustryCatalogView>
{
    public async Task<IndustryCatalogView> Handle(IndustryGetQuery request, CancellationToken ct)
    {
        var r = await HandleCoreAsync(request, ct);
        return IndustryCatalogView.From(r);
    }

    private async Task<Industry> HandleCoreAsync(IndustryGetQuery request, CancellationToken ct)
    {
        var id = request.id;
        await actor.SuperAdminAsync(ct);
        return await actions.FindAsync(id, ct);
    }
}
