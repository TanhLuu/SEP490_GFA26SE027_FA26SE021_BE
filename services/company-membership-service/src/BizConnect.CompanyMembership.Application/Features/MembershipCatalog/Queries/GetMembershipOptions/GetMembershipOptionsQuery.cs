using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetMembershipOptions;
public sealed record GetMembershipOptionsQuery(Guid CompanyId, Guid TenantId) : IQuery<MembershipOptions>;
