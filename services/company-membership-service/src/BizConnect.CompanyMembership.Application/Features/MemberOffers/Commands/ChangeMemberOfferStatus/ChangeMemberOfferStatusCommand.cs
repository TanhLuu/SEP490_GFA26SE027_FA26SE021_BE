using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.MemberOffers.Commands.ChangeMemberOfferStatus;

public sealed record ChangeMemberOfferStatusCommand(Guid CompanyId, Guid MembershipId, Guid OfferId, MemberOfferStatus Target, VersionCommand Input) : ICommand<MemberOffer>;
