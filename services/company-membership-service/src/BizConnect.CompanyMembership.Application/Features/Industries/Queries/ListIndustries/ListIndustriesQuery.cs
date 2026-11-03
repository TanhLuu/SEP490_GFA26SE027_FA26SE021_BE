using BizConnect.CompanyMembership.Application.Features.Industries;
using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Industries.Queries.ListIndustries;
public sealed record ListIndustriesQuery(string? Search, int PageNumber, int PageSize) : IQuery<IReadOnlyList<IndustryCatalogView>>;
