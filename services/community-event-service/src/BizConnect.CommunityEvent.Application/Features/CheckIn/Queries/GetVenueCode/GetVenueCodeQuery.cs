using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.CheckIn.Queries.GetVenueCode;
/// <summary>Staff (EVENT_CHECKIN) display the current venue code; the screen re-reads it every window.</summary>
public sealed record GetVenueCodeQuery(Guid Tenant, Guid EventId) : IQuery<VenueCodeDto>;
