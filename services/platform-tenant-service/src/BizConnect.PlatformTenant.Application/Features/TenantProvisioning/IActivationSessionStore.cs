namespace BizConnect.PlatformTenant.Application.Features.TenantProvisioning;
public interface IActivationSessionStore
{
    Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct, Func<Exception, Task<T>> concurrency, Func<Exception, Task<T>> update);
}
