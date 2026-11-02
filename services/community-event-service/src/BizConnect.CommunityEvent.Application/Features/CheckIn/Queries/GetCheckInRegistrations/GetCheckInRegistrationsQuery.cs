using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.CheckIn.Queries.GetCheckInRegistrations;
public sealed record GetCheckInRegistrationsQuery(Guid Tenant, Guid EventId, PageRequest Page, string? Status, bool? CheckedIn, Guid? Account, Guid? Company) : IQuery<PageResult<RegistrationCheckInDto>>;
