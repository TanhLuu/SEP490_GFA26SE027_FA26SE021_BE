using System.Data;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
public interface ISubscriptionSessionStore
{
    Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct, string? conflict = null, IsolationLevel? isolation = null);
    void Clear();
}
