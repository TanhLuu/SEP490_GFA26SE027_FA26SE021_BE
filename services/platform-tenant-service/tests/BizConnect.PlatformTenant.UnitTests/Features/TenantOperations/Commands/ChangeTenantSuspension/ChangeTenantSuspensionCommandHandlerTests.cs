using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.ChangeTenantSuspension;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantOperations.Commands.ChangeTenantSuspension;

/// <summary>
/// Restoring a suspended tenant gives an overdue request a new deadline.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ChangeTenantSuspensionCommandHandlerTests
{
    private readonly FakeTenantStore _store = new();
    private readonly TestAccount _actor = new();
    private readonly TestClock _clock = new();

    private Task<TenantLifecycleResponse> Change(bool suspend = true, long? version = null) =>
        new ChangeTenantSuspensionCommandHandler(_store, _store, _actor, _clock).Handle(new(TestData.TenantId, suspend, new() { Version = version ?? _store.Row!.Version, Reason = "Manual platform review" }), default);

    [Fact]
    public async Task RestoresSuspendedTenant()
    {
        _store.Row = TestData.Tenant(TenantStatus.SUSPENDED);

        Assert.Equal(TenantStatus.ACTIVE, (await Change(false)).Status);
        Assert.Equal(1, _store.Saves);
    }

    [Fact]
    public async Task RestorationGivesAnOverdueRequestAFreshDeadline()
    {
        _store.Row = TestData.Tenant(TenantStatus.SUSPENDED);
        var request = new BizConnect.PlatformTenant.Domain.Entities.AssociationVerification { VerificationId = Guid.NewGuid(), TenantId = TestData.TenantId, Kind = AssociationVerificationKind.REVERIFICATION,
            Status = AssociationVerificationStatus.DRAFT, Severity = AssociationVerificationSeverity.SUSPEND, SuspendedByCase = true, DueAt = _clock.GetUtcNow().AddDays(-1), Version = 1 };
        _store.Suspensions.Add(request);

        await Change(false);

        Assert.Equal((false, _clock.GetUtcNow().AddDays(14)), (request.SuspendedByCase, request.DueAt));
        Assert.False(BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.EnforceAssociationDocuments.EnforceAssociationDocumentsCommandHandler.Overdue(request, _clock.GetUtcNow()));
    }

    [Fact]
    public async Task UnknownTenant()
    {
        _store.Row = null;

        await Assert.ThrowsAsync<NotFoundException>(() => new ChangeTenantSuspensionCommandHandler(_store, _store, _actor, _clock)
            .Handle(new(TestData.TenantId, true, new() { Version = 1, Reason = "Manual platform review" }), default));
        Assert.Equal(0, _store.Saves);
    }

}
