using BizConnect.IAM.Application.Common;
using Grpc.Core;

namespace BizConnect.IAM.API.GrpcServices;
// Transport representation only; application authorization and lifecycle remain authoritative.
public sealed class GrpcFaultInterceptor : BizConnect.Grpc.GrpcFaultInterceptor
{
    protected override bool TryMap(Exception exception, out RpcException rpcException)
    {
        if (exception is IamException error)
        {
            rpcException = new RpcException(new Status(error.Kind switch
            {
                ErrorKind.Unauthorized => StatusCode.Unauthenticated,
                ErrorKind.Forbidden => StatusCode.PermissionDenied,
                ErrorKind.NotFound => StatusCode.NotFound,
                ErrorKind.Conflict => StatusCode.FailedPrecondition,
                ErrorKind.Locked => StatusCode.FailedPrecondition,
                ErrorKind.Unavailable => StatusCode.Unavailable,
                _ => StatusCode.InvalidArgument
            }, error.Code));
            return true;
        }
        rpcException = null!;
        return false;
    }
}
