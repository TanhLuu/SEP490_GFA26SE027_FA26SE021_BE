using BizConnect.CommunityEvent.Application.Abstractions.Messaging;

namespace BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.RevokeManualCheckIn;

public sealed record RevokeManualCheckInCommand(Guid TenantId, Guid EventId, Guid RegistrationId,
    Guid AttendanceId, string Reason) : ICommand<bool>, IAllowedWhileSuspended;
