using Grpc.Core;
using Grpc.Core.Interceptors;

namespace BizConnect.Grpc;

/// <summary>Base gRPC server interceptor for unary calls (the only handler kind the service interceptors cover).
/// Maps request-shape exceptions to InvalidArgument and lets each service map its own domain exceptions to the exact
/// RpcException (status, detail, trailers) it returned before. RpcException, cancellation and every unmapped exception
/// propagate unchanged, so the gRPC runtime keeps its own safe Internal default and no exception message leaks.</summary>
public abstract class GrpcFaultInterceptor : Interceptor
{
    public override async Task<TResponse> UnaryServerHandler<TRequest, TResponse>(TRequest request, ServerCallContext context,
        UnaryServerMethod<TRequest, TResponse> continuation)
    {
        try
        {
            return await continuation(request, context);
        }
        catch (FormatException)
        {
            throw InvalidRequest();
        }
        catch (ArgumentException)
        {
            throw InvalidRequest();
        }
        catch (Exception exception) when (TryMap(exception, out var rpcException))
        {
            throw rpcException;
        }
    }

    /// <summary>Maps a service-specific exception to the RpcException the client must receive. Return false to leave
    /// the exception unhandled: the base rethrows the original exception so the runtime reports it as an internal
    /// error without exposing its message.</summary>
    protected abstract bool TryMap(Exception exception, out RpcException rpcException);

    /// <summary>The shared HTTP-style status to gRPC status mapping for domain exceptions that carry an HTTP status code.</summary>
    protected static StatusCode FromHttpStatus(int status) => status switch
    {
        401 => StatusCode.Unauthenticated,
        403 => StatusCode.PermissionDenied,
        404 => StatusCode.NotFound,
        409 => StatusCode.FailedPrecondition,
        400 or 422 => StatusCode.InvalidArgument,
        429 => StatusCode.ResourceExhausted,
        503 => StatusCode.Unavailable,
        _ => StatusCode.Internal
    };

    private static RpcException InvalidRequest() => new(new Status(StatusCode.InvalidArgument, "INVALID_REQUEST"));
}
