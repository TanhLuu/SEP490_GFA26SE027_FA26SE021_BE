using BizConnect.CommunityEvent.Application.Common;
using Grpc.Core;

namespace BizConnect.CommunityEvent.API.GrpcServices;
// Transport representation only; application authorization and lifecycle remain authoritative.
public sealed class GrpcFaultInterceptor : BizConnect.Grpc.GrpcFaultInterceptor
{
    protected override bool TryMap(Exception exception, out RpcException rpcException)
    {
        Status? status = exception switch
        {
            ForbiddenException => new Status(StatusCode.PermissionDenied, "FORBIDDEN"),
            NotFoundException => new Status(StatusCode.NotFound, "NOT_FOUND"),
            ConflictException => new Status(StatusCode.FailedPrecondition, "CONFLICT"),
            UnauthenticatedException => new Status(StatusCode.Unauthenticated, "UNAUTHORIZED"),
            ExternalDependencyUnavailableException => new Status(StatusCode.Unavailable, "DEPENDENCY_UNAVAILABLE"),
            _ => null
        };
        if (status is { } mapped)
        {
            rpcException = new RpcException(mapped);
            return true;
        }
        rpcException = null!;
        return false;
    }
}
