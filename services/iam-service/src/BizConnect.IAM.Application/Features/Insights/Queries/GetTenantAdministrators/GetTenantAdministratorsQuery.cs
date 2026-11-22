using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Insights.Queries.GetTenantAdministrators;

public sealed record GetTenantAdministratorsQuery(Guid Tenant) : IQuery<TenantAdministrators>;
