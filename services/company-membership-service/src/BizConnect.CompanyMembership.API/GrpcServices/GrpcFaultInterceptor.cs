using Grpc.Core;
using Grpc.Core.Interceptors;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.API.GrpcServices;
// Transport representation only; application authorization and lifecycle remain authoritative.
public sealed class GrpcFaultInterceptor : Interceptor
{
    public override async Task<TResponse> UnaryServerHandler<TRequest, TResponse>(TRequest request, ServerCallContext context, UnaryServerMethod<TRequest, TResponse> continuation)
    {
        try
        {
            return await continuation(request, context);
        }
        catch (FormatException)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_REQUEST"));
        }
        catch (ArgumentException)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_REQUEST"));
        }
        catch (BusinessException error)
        {
            throw new RpcException(new Status(error.Status switch
            {
                401 => StatusCode.Unauthenticated,
                403 => StatusCode.PermissionDenied,
                404 => StatusCode.NotFound,
                409 => StatusCode.FailedPrecondition,
                400 or 422 => StatusCode.InvalidArgument,
                429 => StatusCode.ResourceExhausted,
                503 => StatusCode.Unavailable,
                _ => StatusCode.Internal
            }, error.Code));
        }
    }
}
