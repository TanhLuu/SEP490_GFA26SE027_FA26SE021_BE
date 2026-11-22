using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.B2B.Queries.GetCompanyRepresentation;

public sealed record GetCompanyRepresentationQuery(Guid CompanyId, Guid AccountId) : IQuery<CompanyRepresentation>;
