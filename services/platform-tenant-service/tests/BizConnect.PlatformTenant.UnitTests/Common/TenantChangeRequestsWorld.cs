
namespace BizConnect.PlatformTenant.UnitTests.Common;

// Fresh per test instance; this fixture only builds data and handwritten ports.
internal sealed class TenantChangeRequestsWorld
{
    internal readonly FakeChangeRequests Store = new();
    internal readonly FakeTenantStore Operational = new();
    internal readonly TestAccount Actor = new() { IsSuperAdmin = false };
    internal readonly TestClock Clock = new();
}
