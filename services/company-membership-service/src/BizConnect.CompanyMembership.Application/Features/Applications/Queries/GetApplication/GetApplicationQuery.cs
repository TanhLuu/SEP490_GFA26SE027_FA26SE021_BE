using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetApplication;
public sealed record GetApplicationQuery(Guid ApplicationId) : IQuery<MembershipApplicationView>;
