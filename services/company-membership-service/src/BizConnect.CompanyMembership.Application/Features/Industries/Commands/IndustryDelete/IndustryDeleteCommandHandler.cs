using BizConnect.CompanyMembership.Domain.Entities;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Industries;
namespace BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustryDelete;
public sealed class IndustryDeleteCommandHandler(IndustryCatalogActions actions, ICompanyDataStore store, IBusinessActor actor, ICompanyQueryStore queries) : IRequestHandler<IndustryDeleteCommand>
{
    public async Task Handle(IndustryDeleteCommand request, CancellationToken ct)
    {
        var id = request.id;
        await actor.SuperAdminAsync(ct);
        await store.SerializedAsync(IndustryCatalogActions.LockId, async () =>
        {
            var item = await actions.FindAsync(id, ct);
            IndustryCatalogView.RequireCurrent(item, request.version);
            Rules.Require(await queries.CountAsync<CompanyIndustry>(x => x.IndustryId == id, ct) == 0, 409, "INDUSTRY_IN_USE");
            store.Remove(item);
            await store.SaveAsync(ct);
            return true;
        }, ct);
    }
}
