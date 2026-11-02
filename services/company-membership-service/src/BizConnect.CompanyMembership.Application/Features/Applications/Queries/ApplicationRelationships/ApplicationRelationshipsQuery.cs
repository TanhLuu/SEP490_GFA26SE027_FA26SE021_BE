using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.ApplicationRelationships;
public sealed record ApplicationRelationshipsQuery(Guid companyId) : IRequest<IReadOnlyList<AssociationRelationship>>;
