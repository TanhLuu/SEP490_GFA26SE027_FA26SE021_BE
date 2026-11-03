using MediatR;

using BizConnect.CompanyMembership.Application.Features.Applications;
namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.ApplicationRelationships;
public sealed record ApplicationRelationshipsQuery(Guid companyId) : IRequest<IReadOnlyList<AssociationRelationship>>;
