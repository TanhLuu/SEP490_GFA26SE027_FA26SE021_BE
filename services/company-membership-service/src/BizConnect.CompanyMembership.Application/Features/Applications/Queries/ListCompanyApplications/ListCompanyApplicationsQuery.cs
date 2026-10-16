using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListCompanyApplications;

public sealed record ListCompanyApplicationsQuery(Guid CompanyId, MembershipApplicationStatus? Status, int PageNumber, int PageSize) : IQuery<MembershipPage<MembershipApplication>>;
