using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipTags.Commands.SetMembershipTagActive;

public sealed class SetMembershipTagActiveCommandHandler(MembershipMetadataService metadata) : IRequestHandler<SetMembershipTagActiveCommand, MembershipTag>
{
    public Task<MembershipTag> Handle(SetMembershipTagActiveCommand request, CancellationToken cancellationToken)
        => metadata.TagStateAsync(request.TenantId, request.TagId, request.Active, request.Input, cancellationToken);
}
