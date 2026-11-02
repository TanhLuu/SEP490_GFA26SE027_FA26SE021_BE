using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.SyncOfflineCheckIn;
public sealed record SyncOfflineCheckInCommand(Guid Tenant, Guid EventId, OfflineRequest Request) : ICommand<OfflineReceipt>;
