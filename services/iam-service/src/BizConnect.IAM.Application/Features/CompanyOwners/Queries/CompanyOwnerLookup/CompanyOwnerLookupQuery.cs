using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.CompanyOwners.Queries.CompanyOwnerLookup;

public sealed record CompanyOwnerLookupQuery(CompanyOwnerLookupInput Input) : IQuery<IReadOnlyList<CompanyOwnerRecipient>>;
