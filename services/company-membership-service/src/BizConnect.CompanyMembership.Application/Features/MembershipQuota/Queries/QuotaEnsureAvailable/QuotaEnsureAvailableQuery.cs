using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipQuota.Queries.QuotaEnsureAvailable;
public sealed record QuotaEnsureAvailableQuery(Guid tenant) : IRequest;
