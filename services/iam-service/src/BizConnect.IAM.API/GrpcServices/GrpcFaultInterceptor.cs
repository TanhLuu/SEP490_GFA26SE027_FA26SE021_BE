using Grpc.Core;
using Grpc.Core.Interceptors;
using BizConnect.IAM.Application.Common;
namespace BizConnect.IAM.API.GrpcServices;
// Transport representation only; application authorization and lifecycle remain authoritative.
public sealed class GrpcFaultInterceptor : Interceptor
{
    public override async Task<TResponse> UnaryServerHandler<TRequest,TResponse>(TRequest request, ServerCallContext context,
        UnaryServerMethod<TRequest,TResponse> continuation)
    {
        try { return await continuation(request, context); }
        catch (FormatException) { throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_REQUEST")); }
        catch (ArgumentException) { throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_REQUEST")); }
        catch (IamException error) { throw new RpcException(new Status(error.Kind switch { ErrorKind.Unauthorized => StatusCode.Unauthenticated, ErrorKind.Forbidden => StatusCode.PermissionDenied, ErrorKind.NotFound => StatusCode.NotFound, ErrorKind.Conflict => StatusCode.FailedPrecondition, ErrorKind.Locked => StatusCode.FailedPrecondition, ErrorKind.Unavailable => StatusCode.Unavailable, _ => StatusCode.InvalidArgument }, error.Code)); }
    }
}
