using BizConnect.BillingPayment.Application.Common;
using Grpc.Core;

namespace BizConnect.BillingPayment.API.GrpcServices;
// Transport representation only; application authorization and lifecycle remain authoritative.
public sealed class GrpcFaultInterceptor : BizConnect.Grpc.GrpcFaultInterceptor
{
    protected override bool TryMap(Exception exception, out RpcException rpcException)
    {
        if (exception is BillingException error)
        {
            rpcException = new RpcException(new Status(FromHttpStatus(error.Status), error.Code),
                new Metadata { { "http-status", error.Status.ToString(System.Globalization.CultureInfo.InvariantCulture) } });
            return true;
        }
        rpcException = null!;
        return false;
    }
}
