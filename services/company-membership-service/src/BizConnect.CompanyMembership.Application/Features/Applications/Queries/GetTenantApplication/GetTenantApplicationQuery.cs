using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetTenantApplication;

public sealed record GetTenantApplicationQuery(Guid TenantId, Guid ApplicationId) : IQuery<MembershipApplicationView>;
