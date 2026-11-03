using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.B2B.Queries.GetB2BRepresentatives;

public sealed record GetB2BRepresentativesQuery(Guid CompanyId) : IQuery<IReadOnlyList<CompanyRepresentative>>;
