using BizConnect.CompanyMembership.Application.Common;
using Grpc.Core;

namespace BizConnect.CompanyMembership.API.GrpcServices;
// Transport representation only; application authorization and lifecycle remain authoritative.
public sealed class GrpcFaultInterceptor : BizConnect.Grpc.GrpcFaultInterceptor
{
    protected override bool TryMap(Exception exception, out RpcException rpcException)
    {
        if (exception is BusinessException error)
        {
            rpcException = new RpcException(new Status(FromHttpStatus(error.Status), error.Code));
            return true;
        }
        rpcException = null!;
        return false;
    }
}
