using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipTags.Commands.SaveMembershipTag;

public sealed class SaveMembershipTagCommandHandler(MembershipMetadataService metadata) : IRequestHandler<SaveMembershipTagCommand, MembershipTag>
{
    public Task<MembershipTag> Handle(SaveMembershipTagCommand request, CancellationToken cancellationToken)
        => metadata.WriteTagAsync(request.TenantId, request.TagId, request.Input, cancellationToken);
}
