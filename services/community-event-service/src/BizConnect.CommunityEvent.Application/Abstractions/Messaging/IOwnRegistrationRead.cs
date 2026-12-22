namespace BizConnect.CommunityEvent.Application.Abstractions.Messaging;
/// <summary>A read a member keeps while its association is suspended or closed; the handler answers only for the caller's
/// own registration then (see <see cref="Common.InactiveAssociationAccess"/>).</summary>
public interface IOwnRegistrationRead;
