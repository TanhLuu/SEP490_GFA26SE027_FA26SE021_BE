using MediatR;
namespace BizConnect.B2BNetworking.Application;

public interface IB2BPackageAccess
{
    Task RequireAsync(object request, CancellationToken ct);
    Task RequireCompanyAsync(Guid company, CancellationToken ct);
    Task RequireConversationAsync(Guid company, Guid conversation, CancellationToken ct);
    /// <summary>Actor-free check used by background jobs (e.g. recommendation refresh).</summary>
    Task<bool> IsTenantEnabledAsync(Guid tenant, CancellationToken ct);
}
public sealed class B2BPackageBehavior<TRequest, TResponse>(IB2BPackageAccess access) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var type = typeof(TRequest);
        if (type.Namespace?.StartsWith("BizConnect.B2BNetworking.Application", StringComparison.Ordinal) == true
            && !type.Name.Contains("Projection", StringComparison.Ordinal) && type.Name is not ("ResolveBusinessCardQrQuery" or "EnsurePersonalBusinessCardCommand")
            && (type.Name.EndsWith("Command", StringComparison.Ordinal) || type.Name.EndsWith("Query", StringComparison.Ordinal)))
            await access.RequireAsync(request, ct);
        return await next();
    }
}
