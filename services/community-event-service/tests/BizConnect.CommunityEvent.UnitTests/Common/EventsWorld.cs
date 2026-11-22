namespace BizConnect.CommunityEvent.UnitTests.Common;

// Fresh per test instance; this fixture only builds data and handwritten ports.
internal sealed class EventsWorld
{
    internal EventsWorld()
    {
        Requests.Returns(false);
        Requests.Returns(Boundary.Participant);
    }

    internal readonly EventStore Store = new();
    internal readonly EventBoundary Boundary = new();
    internal readonly TestUnit Unit = new();
    internal readonly TestAccess Access = new();
    internal readonly TestClock Clock = new();
    internal readonly TestRequests Requests = new();
}
