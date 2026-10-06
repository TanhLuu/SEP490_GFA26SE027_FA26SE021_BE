using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MemberOffers.Commands.SaveMemberOffer;

public sealed class SaveMemberOfferCommandHandler(MemberOfferService offers) : IRequestHandler<SaveMemberOfferCommand, MemberOffer>
{
    public Task<MemberOffer> Handle(SaveMemberOfferCommand request, CancellationToken cancellationToken)
        => offers.WriteAsync(request.CompanyId, request.MembershipId, request.OfferId, request.Input, cancellationToken);
}
