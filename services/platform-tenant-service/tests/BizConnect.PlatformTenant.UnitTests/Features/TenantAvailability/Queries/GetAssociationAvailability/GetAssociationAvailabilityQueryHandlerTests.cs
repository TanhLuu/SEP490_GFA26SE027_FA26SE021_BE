using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantAvailability.Queries.GetAssociationAvailability;
using BizConnect.PlatformTenant.Application.Features.TenantAvailability;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantAvailability.Queries.GetAssociationAvailability;

/// <summary>
/// Keep the administrative reason for unavailability out of the public response.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetAssociationAvailabilityQueryHandlerTests
{
    private readonly FakeTenantStore _store = new();
    private readonly TestAccount _actor = new();

    private Task<AssociationAvailabilityView?> Read(GetAssociationAvailabilityQuery request, CancellationToken ct = default) =>
        new GetAssociationAvailabilityQueryHandler(_store, _actor).Handle(request, ct);

    [Trait("Type", "N")]
    [Fact]
    public async Task PublicCallerCannotSeeAdministrativeReason()
    {
        _store.Row = TestData.Tenant(TenantStatus.SUSPENDED);
        _actor.IsSuperAdmin = false;
        _actor.TenantId = Guid.NewGuid();

        var result = await Read(new(TestData.TenantId));

        Assert.Equal("SUSPENDED", result!.Status);
        Assert.Null(result.Reason);
    }
}
