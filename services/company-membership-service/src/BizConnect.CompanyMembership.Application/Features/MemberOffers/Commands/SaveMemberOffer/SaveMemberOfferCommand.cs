using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.MemberOffers.Commands.SaveMemberOffer;

public sealed record SaveMemberOfferCommand(Guid CompanyId, Guid MembershipId, Guid? OfferId, MemberOfferInput Input) : ICommand<MemberOffer>;
