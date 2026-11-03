using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.UnitTests.Common;
public sealed class FakeInvitationDelivery : IMembershipInvitationDelivery
{
    public Exception? Failure { get; set; }
    public List<Guid> Calls { get; } = [];
    public HashSet<Guid> Delivered { get; } = [];
    public Task DeliverAsync(Guid invitation,CancellationToken ct) { Calls.Add(invitation); if(Failure is not null) throw Failure; Delivered.Add(invitation); return Task.CompletedTask; }
}
