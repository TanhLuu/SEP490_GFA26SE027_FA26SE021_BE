using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;

namespace BizConnect.PlatformTenant.UnitTests.Common;

// Fresh per test instance; this fixture only builds data and handwritten ports.
internal sealed class TenantSubscriptionsWorld
{
    internal readonly FakeSubscriptions Store = new();
    internal readonly FakeAiAdministration Usage = new();
    internal readonly TestAccount Actor = new();
    internal readonly TestClock Clock = new();
    internal TenantAccessPolicy Access() => new(Actor);
    internal TenantSubscriptionsActions Actions() => new(Store, Store, Store, Store, Store, Usage);
}
