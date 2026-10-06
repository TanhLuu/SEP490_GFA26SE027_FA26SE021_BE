using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MemberOffers.Commands.ChangeMemberOfferStatus;

public sealed class ChangeMemberOfferStatusCommandHandler(MemberOfferService offers) : IRequestHandler<ChangeMemberOfferStatusCommand, MemberOffer>
{
    public Task<MemberOffer> Handle(ChangeMemberOfferStatusCommand request, CancellationToken cancellationToken)
        => offers.StateAsync(request.CompanyId, request.MembershipId, request.OfferId, request.Target, request.Input, cancellationToken);
}
