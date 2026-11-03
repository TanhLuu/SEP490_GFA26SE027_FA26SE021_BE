using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeLimits;
public sealed class KnowledgeLimitsQueryHandler(IBusinessActor actor, IAssociationKnowledgeOptions options) : IRequestHandler<KnowledgeLimitsQuery, object>
{
    public async Task<object> Handle(KnowledgeLimitsQuery request, CancellationToken ct)
    {
        var tenant = request.tenant;
        await actor.AssociationAsync(tenant, ct);
        return new
        {
            options.MaxFileBytes,
            options.MaxDocumentsPerTenant,
            options.AllowedFileTypes,
            options.MaxPages,
            options.CharactersPerPage
        };
    }
}
