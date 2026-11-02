using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using Grpc.Core;
using Grpc.Core.Interceptors;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.API.GrpcServices;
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
        catch (ForbiddenException)
        {
            throw new RpcException(new Status(StatusCode.PermissionDenied, "FORBIDDEN"));
        }
        catch (NotFoundException)
        {
            throw new RpcException(new Status(StatusCode.NotFound, "NOT_FOUND"));
        }
        catch (ConflictException)
        {
            throw new RpcException(new Status(StatusCode.FailedPrecondition, "CONFLICT"));
        }
        catch (ApplicationValidationException)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_REQUEST"));
        }
        catch (ServiceUnavailableException)
        {
            throw new RpcException(new Status(StatusCode.Unavailable, "DEPENDENCY_UNAVAILABLE"));
        }
    }
}
