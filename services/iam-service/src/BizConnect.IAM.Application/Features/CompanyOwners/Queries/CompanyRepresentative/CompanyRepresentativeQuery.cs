using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.CompanyOwners.Queries.CompanyRepresentative;

public sealed record CompanyRepresentativeQuery(Guid CompanyId) : IQuery<CompanyRepresentativeName>;
