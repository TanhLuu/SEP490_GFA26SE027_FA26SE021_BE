using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipTags.Queries.ListMembershipTags;

public sealed class ListMembershipTagsQueryHandler(MembershipMetadataService metadata) : IRequestHandler<ListMembershipTagsQuery, MembershipPage<MembershipTag>>
{
    public Task<MembershipPage<MembershipTag>> Handle(ListMembershipTagsQuery request, CancellationToken cancellationToken)
        => metadata.TagsAsync(request.TenantId, request.Search, request.Status, request.PageNumber, request.PageSize, cancellationToken);
}
