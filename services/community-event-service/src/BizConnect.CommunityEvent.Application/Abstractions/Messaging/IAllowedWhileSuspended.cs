namespace BizConnect.CommunityEvent.Application.Abstractions.Messaging;
/// <summary>What the Association Admin still does while the association is suspended, so that companies that paid are not
/// left waiting: cancel an event, record its refunds, check participants in, confirm that an event took place.
/// The package is not checked either, as it may have expired during the suspension.</summary>
public interface IAllowedWhileSuspended;
