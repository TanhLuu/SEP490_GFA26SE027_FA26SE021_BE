using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetTenantApplication;
public sealed record GetTenantApplicationQuery(Guid TenantId, Guid ApplicationId) : IQuery<MembershipApplicationView>;
