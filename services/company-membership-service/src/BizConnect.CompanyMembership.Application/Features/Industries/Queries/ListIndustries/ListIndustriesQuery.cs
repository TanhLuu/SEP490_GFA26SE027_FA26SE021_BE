using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Industries.Queries.ListIndustries;

public sealed record ListIndustriesQuery(string? Search, int PageNumber, int PageSize) : IQuery<IReadOnlyList<Industry>>;
