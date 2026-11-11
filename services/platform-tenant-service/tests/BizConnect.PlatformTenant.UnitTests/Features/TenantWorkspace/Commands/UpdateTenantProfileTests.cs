using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UpdateTenantProfile;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantWorkspace.Commands;

// FN-014-01 Update permitted information and branding
public sealed class UpdateTenantProfileTests
{
    private readonly FakeTenantStore _store = new();
    private readonly TestAccount _actor = new();
    private readonly TestClock _clock = new() { Now = TestData.Now.AddHours(1) };
    private TenantAccessPolicy Access() => new(_actor);
    private TenantOperationalPolicy Gate() => new(_store);
    private TenantWorkspaceActions Actions() => new(_store, Gate(), _clock);
    private void Deny(string permission) { _actor.IsSuperAdmin = false; _actor.TenantId = Guid.NewGuid(); _actor.Granted.Add(permission); }

    private Task<TenantProfileResponse> Update(DateTimeOffset? version = null) =>
        new UpdateTenantProfileCommandHandler(Access(), _clock, Gate(), _actor, Actions()).Handle(new(TestData.TenantId, new("Business network", version ?? TestData.Now)), default);

    [Fact, UnitCase("FN-014-01", "UTCID08", "N", Pre = "Association profile without description", Input = "New description; current profile timestamp",
        Return = "Description saved, identity retained, audit row added", Exception = "None")]
    public async Task FN014_01_UTCID08_UpdatesDescriptionAndRecordsHistory()
    {
        var result = await Update();

        Assert.Equal(("Business network", _clock.Now), (result.Description, result.UpdatedAt));
        Assert.Equal("office@example.com", _store.Row!.Profile!.ContactEmail);
        Assert.Equal(("DESCRIPTION", "Business network"), (_store.Added.OfType<TenantProfileChange>().Single().Field, _store.Row.Profile.Description));
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-014-01", "UTCID11", "A", Pre = "Profile updated after the caller loaded it", Input = "Old profile timestamp",
        Return = "Stored description unchanged", Exception = "ConflictException")]
    public async Task FN014_01_UTCID11_RejectsStaleProfile()
    {
        await Assert.ThrowsAsync<ConflictException>(() => Update(TestData.Now.AddDays(-1)));
        Assert.Null(_store.Row!.Profile!.Description);
        Assert.Equal(0, _store.Saves);
    }
}
