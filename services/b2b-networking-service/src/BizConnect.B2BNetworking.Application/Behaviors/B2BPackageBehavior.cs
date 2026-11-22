using BizConnect.B2BNetworking.Application.Abstractions.Messaging;
using BizConnect.B2BNetworking.Application.Common;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Behaviors;

public sealed class B2BPackageBehavior<TRequest, TResponse>(IB2BPackageAccess access) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        if (request is ISystemRequest or IPackageExemptRequest) return await next();
        var type = typeof(TRequest);
        if (type.Namespace?.StartsWith("BizConnect.B2BNetworking.Application", StringComparison.Ordinal) == true
            && !type.Name.Contains("Projection", StringComparison.Ordinal) && type.Name is not ("ResolveBusinessCardQrQuery" or "GetPersonalBusinessCardQuery")
            && (type.Name.EndsWith("Command", StringComparison.Ordinal) || type.Name.EndsWith("Query", StringComparison.Ordinal)))
            await access.RequireAsync(request, ct);
        return await next();
    }
}
