using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipTags.Queries.GetMembershipTag;

public sealed class GetMembershipTagQueryHandler(MembershipMetadataService metadata) : IRequestHandler<GetMembershipTagQuery, MembershipTag>
{
    public Task<MembershipTag> Handle(GetMembershipTagQuery request, CancellationToken cancellationToken)
        => metadata.TagAsync(request.TenantId, request.TagId, cancellationToken);
}
