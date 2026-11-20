using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;

namespace BizConnect.PlatformTenant.UnitTests.Common;

// Fresh per test instance; this fixture only builds data and handwritten ports.
internal sealed class SupportRequestsWorld
{
    internal readonly FakeSupportStore Store = new();
    internal readonly FakePrivateFiles Files = new();
    internal readonly TestAccount Actor = new();
    internal readonly TestClock Clock = new();
    internal TenantAccessPolicy Access() => new(Actor);
    internal SupportRequestsActions Actions() => new(Store, Store, Store, Store, Files, Access(), Actor);
}
