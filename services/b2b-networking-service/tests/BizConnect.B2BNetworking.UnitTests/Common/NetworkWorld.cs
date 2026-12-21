using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.Meetings;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;

namespace BizConnect.B2BNetworking.UnitTests.Common;

/// <summary>Companies A (the caller) and B in association T1, with every store a networking handler touches.</summary>
public sealed class NetworkWorld
{
    public readonly Guid Tenant = Guid.NewGuid();
    public readonly Guid A = Guid.NewGuid();
    public readonly Guid B = Guid.NewGuid();
    public readonly FixedClock Clock = new();
    public readonly NetworkingStore Networking = new();
    public readonly NeedStore Needs = new();
    public readonly MessagingStore Messaging = new();
    public readonly MeetingStore Meetings = new();
    public readonly Outbox Outbox = new();
    public readonly Benefits Benefits = new();
    public readonly UnitOfWork Work = new();

    /// <summary>The signed-in owner of A by default; set to act as B.</summary>
    public TestActor Actor { get; set; }

    public NetworkWorld() => Actor = TestActor.Owner(A);

    public TestActor ActAs(Guid company) => Actor = TestActor.Owner(company);

    public NetworkingActions Actions(IEventConnectionVerifier? verifier = null) =>
        new(Actor, Needs, Networking, Work, Outbox, Clock, Messaging, MeetingActions(), verifier ?? new DeferredEventConnectionVerifier());

    public ConnectionRequestActions Requests(NetworkingOptions? options = null, IEventConnectionVerifier? verifier = null) =>
        new(Actor, verifier ?? new DeferredEventConnectionVerifier(), Networking, new ConnectionContextValidator(Needs, Networking),
            Work, Clock, Benefits.Gate, Actions(verifier), options);

    public BusinessNeedActions NeedActions() => new(Actor, Needs, Work, Clock, Benefits.Gate);

    public MeetingActions MeetingActions(bool represents = true) =>
        new(Meetings, Work, new Representation(represents), Actor, Clock, Outbox, Benefits.Gate);

    /// <summary>A connection requested by A at T0, moved to <paramref name="status"/> when not PENDING.</summary>
    public Connection Connection(ConnectionStatus status = ConnectionStatus.PENDING)
    {
        var c = ConnectionRules.Request(A, B, TestData.T0);
        if (status == ConnectionStatus.CLOSED)
        {
            c.Transition(B, ConnectionStatus.CONNECTED, 0, TestData.T0);
            c.Transition(A, ConnectionStatus.CLOSED, c.Version, TestData.T0);
        }
        else if (status != ConnectionStatus.PENDING)
        {
            c.Transition(B, status, 0, TestData.T0);
        }
        Networking.Connections.Add(c);
        Meetings.Connections.Add(c);
        return c;
    }
}
