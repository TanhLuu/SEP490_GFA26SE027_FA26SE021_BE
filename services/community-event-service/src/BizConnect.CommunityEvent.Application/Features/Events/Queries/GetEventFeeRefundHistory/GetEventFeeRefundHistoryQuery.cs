using BizConnect.CommunityEvent.Application.Abstractions.Messaging;

namespace BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEventFeeRefundHistory;
/// <summary>Every refund statement recorded for one registration of a cancelled paid event, newest first.</summary>
public sealed record GetEventFeeRefundHistoryQuery(Guid Tenant, Guid EventId, Guid RegistrationId) : IQuery<IReadOnlyList<EventFeeRefundHistoryEntry>>;
