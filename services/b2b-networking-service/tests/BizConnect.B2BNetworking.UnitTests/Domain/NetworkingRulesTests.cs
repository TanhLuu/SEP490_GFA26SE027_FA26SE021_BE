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

    [Fact]
    public void Introducing_oneself_is_refused_because_it_is_a_connection_request()
    {
        Assert.Equal("SELF_INTRODUCTION_NOT_ALLOWED", Violation(() => BusinessIntroductionRules.Send("BUSINESS", _a, _a, _b, null, null, T0)));
        Assert.Equal("SELF_INTRODUCTION_NOT_ALLOWED", Violation(() => BusinessIntroductionRules.Send("BUSINESS", _b, _a, _b, null, null, T0)));
    }

    // FN-038-02 View, accept or decline requests
    [Fact, UnitCase("FN-038-02", "UTCID01", "N", Pre = "PENDING request A -> B", Input = "B accepts", Return = "CONNECTED; connected time set")]
    public void FN038_02_UTCID01_RecipientAccepts()
    {
        var c = With(ConnectionStatus.CONNECTED);

        Assert.Equal(ConnectionStatus.CONNECTED, c.Status);
        Assert.NotNull(c.ConnectedAt);
    }

    [Fact, UnitCase("FN-038-02", "UTCID03", "A", Pre = "PENDING request A -> B", Input = "A accepts its own request", Return = "Still PENDING",
        Exception = "NetworkingRuleViolation CONNECTION_RECIPIENT_REQUIRED")]
    public void FN038_02_UTCID03_RequesterCannotAccept() =>
        Assert.Equal("CONNECTION_RECIPIENT_REQUIRED", Violation(() => Pending().Transition(_a, ConnectionStatus.CONNECTED, 0, T0)));

    [Fact, UnitCase("FN-038-02", "UTCID07", "B", Pre = "Connection at version 0", Input = "B accepts with version 99", Return = "Still PENDING",
        Exception = "NetworkingRuleViolation CONNECTION_VERSION_CONFLICT (409)")]
    public void FN038_02_UTCID07_StaleVersionIsConflict() =>
        Assert.True(Assert.Throws<NetworkingRuleViolation>(() => Pending().Transition(_b, ConnectionStatus.CONNECTED, 99, T0)).Conflict);

}
