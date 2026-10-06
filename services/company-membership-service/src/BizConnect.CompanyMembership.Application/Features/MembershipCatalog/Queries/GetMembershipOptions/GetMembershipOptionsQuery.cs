using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetMembershipOptions;

public sealed record GetMembershipOptionsQuery(Guid CompanyId, Guid TenantId) : IQuery<MembershipOptions>;
