using MediatR;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.BusinessCards.Queries.GetPersonalBusinessCard;

public sealed record GetPersonalBusinessCardQuery(Guid CompanyId) : IQuery<PersonalBusinessCardView>;
