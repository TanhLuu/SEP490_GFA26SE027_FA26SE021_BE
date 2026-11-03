using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantAvailability.Queries.GetAssociationAvailability;
using BizConnect.PlatformTenant.Application.Features.TenantAvailability;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantAvailability.Queries;

// FN-013-01 Look up associations and operational status
public sealed class GetAssociationAvailabilityTests
{
    private readonly FakeTenantStore _store = new();
    private readonly TestAccount _actor = new();

    private Task<AssociationAvailabilityView?> Read(GetAssociationAvailabilityQuery request, CancellationToken ct = default) =>
        new GetAssociationAvailabilityQueryHandler(_store, _actor).Handle(request, ct);

    [Fact, UnitCase("FN-013-01", "UTCID03", "N", Pre = "Caller belongs to suspended association", Input = "Availability lookup",
        Return = "Current status and administrative reason", Exception = "None")]
    public async Task FN013_01_UTCID03_OwnerSeesSuspensionReason()
    {
        _store.Row = TestData.Tenant(TenantStatus.SUSPENDED);

        var result = await Read(new(TestData.TenantId));

        Assert.Equal(("SUSPENDED", "Legal review"), (result!.Status, result.Reason));
    }

    [Fact, UnitCase("FN-013-01", "UTCID04", "A", Pre = "Caller belongs to another association", Input = "Availability lookup",
        Return = "Reason redacted", Exception = "None")]
    public async Task FN013_01_UTCID04_PublicCallerCannotSeeAdministrativeReason()
    {
        _store.Row = TestData.Tenant(TenantStatus.SUSPENDED);
        _actor.IsSuperAdmin = false;
        _actor.TenantId = Guid.NewGuid();

        var result = await Read(new(TestData.TenantId));

        Assert.Equal("SUSPENDED", result!.Status);
        Assert.Null(result.Reason);
    }
}
