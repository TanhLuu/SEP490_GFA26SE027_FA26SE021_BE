using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Notices.Commands.DispatchNoticeDelivery;
/// <summary>Worker step: one page of a notice delivery or reminder. False when nothing is pending.</summary>
public sealed record DispatchNoticeDeliveryCommand() : IRequest<bool>, IInternalCommunityRequest;
