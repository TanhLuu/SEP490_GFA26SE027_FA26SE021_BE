using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Industries.Queries.ListIndustries;

public sealed class ListIndustriesQueryHandler(CompanyProfileService profiles) : IRequestHandler<ListIndustriesQuery, IReadOnlyList<Industry>>
{
    public Task<IReadOnlyList<Industry>> Handle(ListIndustriesQuery request, CancellationToken cancellationToken)
        => profiles.IndustriesAsync(request.Search, request.PageNumber, request.PageSize, cancellationToken);
}
