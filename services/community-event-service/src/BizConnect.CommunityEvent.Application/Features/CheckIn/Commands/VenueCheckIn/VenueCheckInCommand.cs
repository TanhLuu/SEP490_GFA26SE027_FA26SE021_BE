using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.VenueCheckIn;
/// <summary>The participant scans the venue code: attendance for the caller's own CONFIRMED registration only.</summary>
public sealed record VenueCheckInCommand(Guid Tenant, Guid EventId, VenueCheckInRequest Request) : ICommand<CheckInReceipt>
{
    public override string ToString() => "VenueCheckInCommand { Request = [REDACTED] }";
}
