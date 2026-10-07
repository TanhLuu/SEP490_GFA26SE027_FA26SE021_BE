using BizConnect.B2BNetworking.Application.Meetings;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class MeetingTestState
{
    public Dictionary<Guid, Guid> Accounts { get; } = [];
    public Func<Task>? OnVerify { get; set; }
}
public sealed class TestMeetingParticipantVerifier(B2BNetworkingDbContext db, MeetingTestState state) : IMeetingParticipantVerifier
{
    public async Task<bool> RepresentsAsync(Guid account, Guid company, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null) throw new InvalidOperationException("Account verification inside transaction");
        var callback = state.OnVerify; state.OnVerify = null;
        if (callback is not null) await callback();
        return state.Accounts.TryGetValue(account, out var mapped) && mapped == company;
    }
}
