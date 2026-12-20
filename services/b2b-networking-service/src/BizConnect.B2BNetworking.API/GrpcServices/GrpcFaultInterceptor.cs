using BizConnect.B2BNetworking.Application.Common;
using Grpc.Core;

namespace BizConnect.B2BNetworking.API.GrpcServices;
// Transport representation only; application authorization and lifecycle remain authoritative.
public sealed class GrpcFaultInterceptor : BizConnect.Grpc.GrpcFaultInterceptor
{
    protected override bool TryMap(Exception exception, out RpcException rpcException)
    {
        if (exception is RequestFailure error)
        {
            rpcException = new RpcException(new Status(FromHttpStatus(error.Status), error.Code));
            return true;
        }
        rpcException = null!;
        return false;
    }
}
