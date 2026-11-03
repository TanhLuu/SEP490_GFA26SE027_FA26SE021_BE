using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetApplication;
public sealed record GetApplicationQuery(Guid ApplicationId) : IQuery<MembershipApplicationView>;
