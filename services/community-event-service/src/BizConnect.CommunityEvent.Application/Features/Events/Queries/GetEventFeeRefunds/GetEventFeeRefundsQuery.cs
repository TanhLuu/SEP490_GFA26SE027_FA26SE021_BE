using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;

namespace BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEventFeeRefunds;
/// <summary>Registrations of a cancelled paid event whose fee was collected, with the refund the association recorded.</summary>
public sealed record GetEventFeeRefundsQuery(Guid Tenant, Guid Id, PageRequest Page) : IQuery<PageResult<EventRegistrationDto>>;
