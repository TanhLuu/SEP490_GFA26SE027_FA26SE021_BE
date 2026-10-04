using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Payments;

namespace BizConnect.BillingPayment.Testing;

// Controlled local HTTP fixture only. No public SMTP/payment network and no real merchant credentials.
public sealed class MoMoFixture : HttpMessageHandler, IMoMoSecretResolver
{
    public const string Access = "fixture-access-not-real";
    public const string Secret = "fixture-secret-not-real";
    public readonly ConcurrentBag<JsonElement> Requests = [];
    public int RefundResultCode {get;set;}
    public long RefundTransId {get;set;}=987654321;
    public long RefundAmount {get;set;}=500000;
    public Func<Task>? RefundBarrier {get;set;}
    public int CreateResultCode { get; set; }
    public int QueryResultCode { get; set; }
    public long TransId { get; set; } = 123456789;
    public bool WrongAmount { get; set; }
    public bool WrongPartner { get; set; }
    public bool BadSignature { get; set; }
    public string? Failure { get; set; }
    public Func<Task>? QueryBarrier { get; set; }
    public static string Hmac(string canonical) => Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(Secret),
        Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
    public Task<MoMoCredentials> ResolveAsync(string reference, CancellationToken ct) => Task.FromResult(new MoMoCredentials(Access, Secret));
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (Failure == "timeout") throw new TaskCanceledException("fixture-raw-provider-secret-must-not-leak");
        if (Failure == "network") throw new HttpRequestException("fixture-raw-provider-secret-must-not-leak");
        if (Failure == "json") return new(HttpStatusCode.OK) { Content = new StringContent("{invalid") };
        var body = JsonSerializer.Deserialize<JsonElement>(await request.Content!.ReadAsStringAsync(ct)); Requests.Add(body.Clone());
        var query = request.RequestUri!.AbsolutePath.EndsWith("/query", StringComparison.Ordinal);
        var partner = body.GetProperty("partnerCode").GetString()!; var order = body.GetProperty("orderId").GetString()!;
        var id = body.GetProperty("requestId").GetString()!;
        var path=request.RequestUri!.AbsolutePath;
        if(path is "/v2/gateway/api/refund" or "/v2/gateway/api/refund/query"){
            var refundQuery=path.EndsWith("/query",StringComparison.Ordinal);
            var refundAmount=refundQuery?RefundAmount:body.GetProperty("amount").GetInt64();
            var canonical=refundQuery?$"accessKey={Access}&orderId={order}&partnerCode={partner}&requestId={id}":
                $"accessKey={Access}&amount={refundAmount}&description={body.GetProperty("description").GetString()}&orderId={order}&partnerCode={partner}&requestId={id}&transId={body.GetProperty("transId").GetInt64()}";
            if(body.GetProperty("signature").GetString()!=Hmac(canonical))throw new InvalidOperationException("Invalid refund request HMAC");
            if(RefundBarrier is not null)await RefundBarrier();
            if(WrongAmount)refundAmount++;
            if(WrongPartner)partner="OTHER";
            var at=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if(refundQuery)return Response(new{partnerCode=partner,orderId=order,requestId=id,resultCode=0,responseTime=at,
                refundTrans=new[]{new{orderId=order,amount=refundAmount,resultCode=RefundResultCode,transId=RefundTransId,createdTime=at}}});
            return Response(new{partnerCode=partner,orderId=order,requestId=id,amount=refundAmount,transId=RefundTransId,resultCode=RefundResultCode,responseTime=at});
        }

        var amount = query ? 500000L : body.GetProperty("amount").GetInt64();
        if (query && QueryBarrier is not null) await QueryBarrier();
        var input = query ? $"accessKey={Access}&orderId={order}&partnerCode={partner}&requestId={id}" :
            $"accessKey={Access}&amount={amount}&extraData=&ipnUrl={body.GetProperty("ipnUrl").GetString()}&orderId={order}&orderInfo={body.GetProperty("orderInfo").GetString()}&partnerCode={partner}&redirectUrl={body.GetProperty("redirectUrl").GetString()}&requestId={id}&requestType=captureWallet";
        if (body.GetProperty("signature").GetString() != Hmac(input)) throw new InvalidOperationException("Fixture rejected invalid official request HMAC");
        if (WrongAmount) amount++;
        if (WrongPartner) partner = "OTHER";
        var time = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); var code = query ? QueryResultCode : CreateResultCode;
        var payUrl = "https://test-payment.momo.vn/v2/gateway/pay?t=fixture";
        if (query) return Response(new { partnerCode = partner, orderId = order, requestId = id, amount, transId = TransId, responseTime = time, resultCode = code, extraData = "" });
        var signature = Hmac($"accessKey={Access}&amount={amount}&message=Fixture&orderId={order}&partnerCode={partner}&payUrl={payUrl}&requestId={id}&responseTime={time}&resultCode={code}");
        return Response(new { partnerCode = partner, orderId = order, requestId = id, amount, responseTime = time, resultCode = code,
            message = "Fixture", payUrl, signature = BadSignature ? new string('0', 64) : signature });
    }
    private static HttpResponseMessage Response(object body) => new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };
    public static MoMoIpn Ipn(Guid invoiceId, Guid intentId, Guid clientId, long amount = 500000, long transId = 123456789, int code = 0)
    {
        var value = new MoMoIpn { PartnerCode = "FIXTURE", OrderId = "BP-" + intentId.ToString("N"), RequestId = clientId.ToString("N"),
            Amount = amount, TransId = transId, ResultCode = code, ResponseTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            OrderInfo = "Billing invoice " + invoiceId.ToString("N"), OrderType = "momo_wallet", PayType = "qr", ExtraData = "", Message = "Fixture" };
        SignIpn(value); return value;
    }
    public static void SignIpn(MoMoIpn value) => value.Signature = Hmac(
        $"accessKey={Access}&amount={value.Amount}&extraData={value.ExtraData}&message={value.Message}&orderId={value.OrderId}&orderInfo={value.OrderInfo}&orderType={value.OrderType}&partnerCode={value.PartnerCode}&payType={value.PayType}&requestId={value.RequestId}&responseTime={value.ResponseTime}&resultCode={value.ResultCode}&transId={value.TransId}");
}
