using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Domain;

/// <summary>Introductions, connection requests and blocking between companies A and B.</summary>
public sealed class NetworkingRulesTests
{
    private static readonly DateTimeOffset T0 = TestData.T0;
    private readonly Guid _a = Guid.NewGuid();
    private readonly Guid _b = Guid.NewGuid();

    private static string Violation(Action action) => Assert.Throws<NetworkingRuleViolation>(action).Message;
    private BusinessIntroduction Introduction() => BusinessIntroductionRules.Send("BUSINESS", Guid.NewGuid(), _a, _b, null, "x", T0);
    private Connection Pending() => ConnectionRules.Request(_a, _b, T0);

    private Connection With(ConnectionStatus status)
    {
        var c = Pending();
        c.Transition(_b, status, 0, T0);
        return c;
    }

    // FN-037-01 Send an introduction between companies
    [Fact, UnitCase("FN-037-01", "UTCID01", "N", Pre = "Business C introduces A to B", Input = "message '  Hai bên cùng lĩnh vực logistics  '", Return = "Introduction SENT; message trimmed")]
    public void FN037_01_UTCID01_SendIntroduction()
    {
        var intro = BusinessIntroductionRules.Send("BUSINESS", Guid.NewGuid(), _a, _b, null, "  Hai bên cùng lĩnh vực logistics  ", T0);

        Assert.Equal(IntroductionStatus.SENT, intro.Status);
        Assert.Equal("Hai bên cùng lĩnh vực logistics", intro.Message);
    }

    [Fact, UnitCase("FN-037-01", "UTCID02", "A", Pre = "Introducer", Input = "introduce A to A", Return = "No introduction", Exception = "NetworkingRuleViolation INVALID_CONNECTION_PAIR")]
    public void FN037_01_UTCID02_SameCompanyIsRejected() =>
        Assert.Equal("INVALID_CONNECTION_PAIR", Violation(() => BusinessIntroductionRules.Send("BUSINESS", Guid.NewGuid(), _a, _a, null, null, T0)));

    [Fact, UnitCase("FN-037-01", "UTCID03", "B", Pre = "Message max 4000 characters", Input = "message of 4001 characters", Return = "No introduction",
        Exception = "NetworkingRuleViolation INVALID_NETWORKING_TEXT")]
    public void FN037_01_UTCID03_MessageOver4000IsRejected() =>
        Assert.Equal("INVALID_NETWORKING_TEXT", Violation(() => BusinessIntroductionRules.Send("BUSINESS", Guid.NewGuid(), _a, _b, null, new string('m', 4001), T0)));

    // FN-037-02 View and accept/decline introductions
    [Fact, UnitCase("FN-037-02", "UTCID01", "N", Pre = "Introduction SENT to B", Input = "B accepts", Return = "ACCEPTED (no connection created automatically)")]
    public void FN037_02_UTCID01_RecipientAccepts()
    {
        var intro = Introduction();
        intro.Respond(_b, accept: true);

        Assert.Equal(IntroductionStatus.ACCEPTED, intro.Status);
    }

    [Fact, UnitCase("FN-037-02", "UTCID02", "A", Pre = "Introduction SENT to B", Input = "company A responds", Return = "Unchanged",
        Exception = "NetworkingRuleViolation INTRODUCTION_RECIPIENT_REQUIRED")]
    public void FN037_02_UTCID02_OnlyRecipientResponds() => Assert.Equal("INTRODUCTION_RECIPIENT_REQUIRED", Violation(() => Introduction().Respond(_a, true)));

    [Fact, UnitCase("FN-037-02", "UTCID03", "A", Pre = "Introduction already ACCEPTED", Input = "B declines afterwards", Return = "Still ACCEPTED",
        Exception = "NetworkingRuleViolation INTRODUCTION_STATE_CONFLICT")]
    public void FN037_02_UTCID03_AnswerIsFinal()
    {
        var intro = Introduction();
        intro.Respond(_b, true);

        Assert.True(Assert.Throws<NetworkingRuleViolation>(() => intro.Respond(_b, false)).Conflict);
    }

    // FN-038-01 Send or withdraw a connection request
    [Fact, UnitCase("FN-038-01", "UTCID01", "N", Pre = "A and B not connected", Input = "A requests a connection to B", Return = "PENDING, requested by A")]
    public void FN038_01_UTCID01_RequestIsPending()
    {
        var c = Pending();

        Assert.Equal(ConnectionStatus.PENDING, c.Status);
        Assert.Equal(_a, c.RequestedByCompanyId);
    }

    [Fact, UnitCase("FN-038-01", "UTCID02", "A", Pre = "Company A", Input = "connect A with A", Return = "No connection", Exception = "NetworkingRuleViolation INVALID_CONNECTION_PAIR")]
    public void FN038_01_UTCID02_SelfConnectionIsRejected() => Assert.Equal("INVALID_CONNECTION_PAIR", Violation(() => CompanyPairRules.Create(_a, _a)));

    [Fact, UnitCase("FN-038-01", "UTCID03", "N", Pre = "PENDING request from A", Input = "A withdraws", Return = "CANCELLED")]
    public void FN038_01_UTCID03_RequesterWithdraws()
    {
        var c = Pending();
        c.Transition(_a, ConnectionStatus.CANCELLED, 0, T0);

        Assert.Equal(ConnectionStatus.CANCELLED, c.Status);
    }

    [Fact, UnitCase("FN-038-01", "UTCID04", "B", Pre = "Pair (A,B) and (B,A)", Input = "build the pair in both orders", Return = "Same pair (direction does not matter)")]
    public void FN038_01_UTCID04_PairIgnoresDirection() => Assert.Equal(CompanyPairRules.Create(_a, _b), CompanyPairRules.Create(_b, _a));

    // FN-038-02 View, accept or decline requests
    [Fact, UnitCase("FN-038-02", "UTCID01", "N", Pre = "PENDING request A -> B", Input = "B accepts", Return = "CONNECTED; connected time set")]
    public void FN038_02_UTCID01_RecipientAccepts()
    {
        var c = With(ConnectionStatus.CONNECTED);

        Assert.Equal(ConnectionStatus.CONNECTED, c.Status);
        Assert.NotNull(c.ConnectedAt);
    }

    [Fact, UnitCase("FN-038-02", "UTCID02", "A", Pre = "PENDING request A -> B", Input = "A accepts its own request", Return = "Still PENDING",
        Exception = "NetworkingRuleViolation CONNECTION_RECIPIENT_REQUIRED")]
    public void FN038_02_UTCID02_RequesterCannotAccept() =>
        Assert.Equal("CONNECTION_RECIPIENT_REQUIRED", Violation(() => Pending().Transition(_a, ConnectionStatus.CONNECTED, 0, T0)));

    [Fact, UnitCase("FN-038-02", "UTCID03", "B", Pre = "Connection at version 0", Input = "B accepts with version 99", Return = "Still PENDING",
        Exception = "NetworkingRuleViolation CONNECTION_VERSION_CONFLICT (409)")]
    public void FN038_02_UTCID03_StaleVersionIsConflict() =>
        Assert.True(Assert.Throws<NetworkingRuleViolation>(() => Pending().Transition(_b, ConnectionStatus.CONNECTED, 99, T0)).Conflict);

    [Fact, UnitCase("FN-038-02", "UTCID04", "N", Pre = "PENDING request A -> B", Input = "B declines", Return = "DECLINED")]
    public void FN038_02_UTCID04_RecipientDeclines() => Assert.Equal(ConnectionStatus.DECLINED, With(ConnectionStatus.DECLINED).Status);

    // FN-038-03 End and resend requests by condition
    [Fact, UnitCase("FN-038-03", "UTCID01", "A", Pre = "Declined at T0; wait 7 days", Input = "A resends at T0+3d", Return = "Still DECLINED",
        Exception = "NetworkingRuleViolation CONNECTION_RETRY_COOLDOWN")]
    public void FN038_03_UTCID01_ResendTooSoon() =>
        Assert.Equal("CONNECTION_RETRY_COOLDOWN", Violation(() => With(ConnectionStatus.DECLINED).RequestAgain(_a, T0.AddDays(3), TimeSpan.FromDays(7))));

    [Fact, UnitCase("FN-038-03", "UTCID02", "B", Pre = "Declined at T0; wait 7 days", Input = "B resends exactly at T0+7d", Return = "PENDING, requested by B")]
    public void FN038_03_UTCID02_ResendWhenWaitEnds()
    {
        var c = With(ConnectionStatus.DECLINED);
        c.RequestAgain(_b, T0.AddDays(7), TimeSpan.FromDays(7));

        Assert.Equal(ConnectionStatus.PENDING, c.Status);
        Assert.Equal(_b, c.RequestedByCompanyId);
    }

    [Fact, UnitCase("FN-038-03", "UTCID03", "N", Pre = "CONNECTED", Input = "A ends the connection", Return = "CLOSED")]
    public void FN038_03_UTCID03_EndConnection()
    {
        var c = With(ConnectionStatus.CONNECTED);
        c.Transition(_a, ConnectionStatus.CLOSED, 1, T0.AddDays(1));

        Assert.Equal(ConnectionStatus.CLOSED, c.Status);
    }

    // FN-038-04 Block or unblock a partner
    [Fact, UnitCase("FN-038-04", "UTCID01", "N", Pre = "CONNECTED", Input = "B blocks A, then B unblocks", Return = "BLOCKED by B, then CLOSED with blocker cleared")]
    public void FN038_04_UTCID01_BlockThenUnblock()
    {
        var c = With(ConnectionStatus.CONNECTED);
        c.Transition(_b, ConnectionStatus.BLOCKED, 1, T0.AddHours(1));
        Assert.Equal(_b, c.BlockedByCompanyId);

        c.Unblock(_b, 2, T0.AddHours(2));

        Assert.Equal(ConnectionStatus.CLOSED, c.Status);
        Assert.Null(c.BlockedByCompanyId);
    }

    [Fact, UnitCase("FN-038-04", "UTCID02", "A", Pre = "A blocked B", Input = "B tries to unblock", Return = "Still BLOCKED", Exception = "NetworkingRuleViolation CONNECTION_BLOCKER_REQUIRED")]
    public void FN038_04_UTCID02_OnlyBlockerUnblocks()
    {
        var c = Pending();
        c.Transition(_a, ConnectionStatus.BLOCKED, 0, T0);

        Assert.Equal("CONNECTION_BLOCKER_REQUIRED", Violation(() => c.Unblock(_b, 1, T0)));
    }

    [Fact, UnitCase("FN-038-04", "UTCID03", "A", Pre = "CONNECTED (not blocked)", Input = "unblock", Return = "Still CONNECTED", Exception = "NetworkingRuleViolation CONNECTION_STATE_CONFLICT")]
    public void FN038_04_UTCID03_UnblockNeedsABlock() =>
        Assert.Equal("CONNECTION_STATE_CONFLICT", Violation(() => With(ConnectionStatus.CONNECTED).Unblock(_a, 1, T0)));
}
