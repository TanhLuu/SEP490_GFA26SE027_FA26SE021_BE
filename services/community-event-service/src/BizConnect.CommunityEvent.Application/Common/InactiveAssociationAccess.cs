namespace BizConnect.CommunityEvent.Application.Common;
/// <summary>Set for one request when a member reads its own registration while the association is suspended or closed:
/// what it paid for and what became of it stays visible, everything else of the association does not.</summary>
public sealed class InactiveAssociationAccess
{
    public bool OwnRegistrationOnly { get; private set; }
    public void LimitToOwnRegistration() => OwnRegistrationOnly = true;
}
