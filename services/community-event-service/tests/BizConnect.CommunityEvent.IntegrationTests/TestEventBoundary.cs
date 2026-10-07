using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Events;

namespace BizConnect.CommunityEvent.IntegrationTests;

internal sealed class TestEventBoundary : IEventParticipantBoundary, IEventFeeConfigurationBoundary
{
    public bool CompanyUsable { get; set; } = true;
    public bool MemberActive { get; set; }
    public Guid Membership { get; } = Guid.NewGuid();
    public bool Unavailable { get; set; }
    public bool WrongContext { get; set; }
    public bool FeeValid { get; set; } = true;
    public bool FeeUnavailable { get; set; }
    public int FeeCalls { get; private set; }
    public Func<Task>? BeforeResolve { get; set; }
    public async Task<EventParticipantContext> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct)
    {
        if (Unavailable) throw new ExternalDependencyUnavailableException();
        if (BeforeResolve is not null) await BeforeResolve();
        return new(WrongContext ? Guid.NewGuid() : tenantId, accountId, companyId, CompanyUsable, MemberActive ? Membership : null, MemberActive);
    }
    public Task<bool> HasValidConfigurationAsync(Guid tenantId, Guid eventId, CancellationToken ct)
    {
        FeeCalls++;
        if (FeeUnavailable) throw new ExternalDependencyUnavailableException();
        return Task.FromResult(FeeValid);
    }
}
