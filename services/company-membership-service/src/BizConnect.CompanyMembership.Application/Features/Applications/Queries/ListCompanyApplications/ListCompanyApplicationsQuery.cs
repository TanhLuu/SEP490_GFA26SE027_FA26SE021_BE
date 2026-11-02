using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListCompanyApplications;
public sealed record ListCompanyApplicationsQuery(Guid CompanyId, MembershipApplicationStatus? Status, int PageNumber, int PageSize) : IQuery<MembershipPage<MembershipApplication>>;
