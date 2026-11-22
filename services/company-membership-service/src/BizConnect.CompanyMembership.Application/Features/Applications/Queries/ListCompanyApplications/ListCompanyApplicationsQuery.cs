using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListCompanyApplications;
public sealed record ListCompanyApplicationsQuery(Guid CompanyId, MembershipApplicationStatus? Status, int PageNumber, int PageSize) : IQuery<MembershipPage<MembershipApplicationSummary>>;
