using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Administration.Queries.ListCompanyOwners;

public sealed record CompanyOwnerContact(Guid AccountId, string DisplayName, string Email, string? Phone, string Status, string? StatusReason);
public sealed record ListCompanyOwnersQuery(Guid CompanyId) : IQuery<IReadOnlyList<CompanyOwnerContact>>;
