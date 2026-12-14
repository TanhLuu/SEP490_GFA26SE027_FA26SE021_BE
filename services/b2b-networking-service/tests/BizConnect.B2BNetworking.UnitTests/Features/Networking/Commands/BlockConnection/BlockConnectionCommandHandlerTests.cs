using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.AcceptConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.BlockConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.CloseConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.DeclineConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.RequestConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.UnblockConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.WithdrawConnection;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Commands.BlockConnection;

public sealed class BlockConnectionCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    [Fact]
    public async Task BlocksPartner()
    {
        var c = _w.Connection(ConnectionStatus.CONNECTED);

        var view = await new BlockConnectionCommandHandler(_w.Actions()).Handle(new BlockConnectionCommand(_w.A, c.ConnectionId, 1), default);

        Assert.Equal("BLOCKED", view.Status);
        Assert.Equal(_w.A, c.BlockedByCompanyId);
        Assert.Contains(c.ConnectionId, _w.Messaging.ClosedConnections);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OnlyFutureMeetingsAreCancelled(bool block)
    {
        var c = _w.Connection(ConnectionStatus.CONNECTED);
        var now = _w.Clock.UtcNow;
        var meetings = new[] { 0, 1, 2 }.Select(i => MeetingRules.Create(c.ConnectionId, _w.Actor.AccountId!.Value,
            "Meeting", null, "ONLINE", null, "https://meet.com/xyz", now.AddDays(i), now.AddDays(i).AddHours(1), now.AddDays(-1))).ToList();
        meetings[0].Status = meetings[1].Status = MeetingStatus.CONFIRMED;
        _w.Meetings.Meetings.AddRange(meetings);
        if (block) await new BlockConnectionCommandHandler(_w.Actions()).Handle(new(_w.A, c.ConnectionId, 1), default);
        else await new CloseConnectionCommandHandler(_w.Actions()).Handle(new(_w.A, c.ConnectionId, 1), default);
        Assert.Equal(MeetingStatus.CONFIRMED, meetings[0].Status);
        Assert.All(meetings.Skip(1), m => Assert.Equal(MeetingStatus.CANCELLED, m.Status));
        Assert.Equal(2, _w.Meetings.History.Count);
    }
}
