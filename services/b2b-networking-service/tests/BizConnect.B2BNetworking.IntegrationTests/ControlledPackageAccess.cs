using BizConnect.B2BNetworking.Application;

namespace BizConnect.B2BNetworking.IntegrationTests;

internal sealed class ControlledPackageAccess : IB2BPackageAccess
{
    public bool Enabled { get; set; } = true;
    public bool Unavailable { get; set; }
    public Task RequireAsync(object request, CancellationToken ct) => Check();
    public Task RequireCompanyAsync(Guid company, CancellationToken ct) => Check();
    public Task RequireConversationAsync(Guid company, Guid conversation, CancellationToken ct) => Check();
    private Task Check()
    {
        if (Unavailable) throw new RequestFailure(503, "PLATFORM_CAPABILITY_UNAVAILABLE");
        if (!Enabled) throw new RequestFailure(403, "B2B_PACKAGE_DISABLED");
        return Task.CompletedTask;
    }
}
