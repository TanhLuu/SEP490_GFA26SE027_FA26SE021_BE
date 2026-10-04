using BizConnect.BillingPayment.Application.Finance;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Payments;

namespace BizConnect.BillingPayment.Infrastructure.Payments;

public sealed class MoMoPaymentClient(HttpClient http, IMoMoSecretResolver resolver) : IMoMoPaymentClient
{
    public async Task<MoMoCreateResult> CreateAsync(MoMoDestination destination, MoMoOrder order, CancellationToken ct)
    {
        var credential = await resolver.ResolveAsync(destination.SecretReference, ct);
        var response = await Post(destination, "/v2/gateway/api/create", new
        {
            partnerCode = destination.PartnerCode, requestId = order.RequestId, orderId = order.OrderId,
            amount = order.Amount, orderInfo = order.OrderInfo, redirectUrl = destination.RedirectUrl.AbsoluteUri,
            ipnUrl = destination.IpnUrl.AbsoluteUri, requestType = "captureWallet", extraData = "", autoCapture = true, lang = "vi",
            signature = MoMoProtocol.Sign(MoMoProtocol.CreateInput(credential.AccessKey, destination, order), credential.SecretKey)
        }, ct);
        using (response)
        {
            var root = response.RootElement;
            var code = Int(root, "resultCode");
            var partner = Text(root, "partnerCode", 50); var id = Text(root, "orderId", 150);
            var request = Text(root, "requestId", 50); var amount = Long(root, "amount");
            var message = Text(root, "message", 1000, true); var time = Long(root, "responseTime");
            var payUrl = Text(root, "payUrl", 4000, true); var signature = Text(root, "signature", 64);
            if (!MoMoProtocol.Matches(signature, MoMoProtocol.CreateResponseInput(credential.AccessKey, partner, id, request,
                    amount, message, payUrl, time, code), credential.SecretKey))
                throw new BillingException(502, "MOMO_RESPONSE_SIGNATURE_INVALID");
            Match(destination, order, partner, id, request, amount, time);
            if (code == 0)
            {
                // Only the HMAC-protected payUrl is exposed. Unsigned QR/deeplink extras are intentionally not returned.
                if (!Uri.TryCreate(payUrl, UriKind.Absolute, out var url) || url.Scheme != "https" ||
                    url.Host != destination.Endpoint.Host || url.UserInfo.Length != 0)
                    throw new BillingException(502, "MOMO_PAYMENT_URL_INVALID");
                return new(code, payUrl);
            }
            return new(code, null);
        }
    }
    public async Task<MoMoVerifiedResult> QueryAsync(MoMoDestination destination, MoMoOrder order, CancellationToken ct, bool allowAmountMismatch = false)
    {
        var credential = await resolver.ResolveAsync(destination.SecretReference, ct);
        var requestId = Guid.NewGuid().ToString("N"); // Query is a new provider request for the stable create orderId.
        using var response = await Post(destination, "/v2/gateway/api/query", new { partnerCode = destination.PartnerCode,
            orderId = order.OrderId, requestId, lang = "vi",
            signature = MoMoProtocol.Sign(MoMoProtocol.QueryInput(credential.AccessKey, destination.PartnerCode, order.OrderId, requestId), credential.SecretKey) }, ct);
        var root = response.RootElement;
        var partner = Text(root, "partnerCode", 50); var id = Text(root, "orderId", 150);
        var request = Text(root, "requestId", 50); var amount = Long(root, "amount"); var time = Long(root, "responseTime");
        // Official Query response has no signature field. Trust only normal TLS from the fixed MoMo endpoint,
        // then require exact correlation and financial facts. Never fabricate an undocumented response HMAC.
        Match(destination, order with { RequestId = requestId, Amount = allowAmountMismatch ? amount : order.Amount }, partner, id, request, amount, time);
        if (amount < 0) throw new BillingException(502, "MOMO_RESULT_MISMATCH");
        return new(partner, id, request, amount, Long(root, "transId"), Int(root, "resultCode"), time);
    }
    public async Task<MoMoVerifiedResult> VerifyIpnAsync(MoMoDestination destination, MoMoOrder order, MoMoIpn value, CancellationToken ct)
    {
        MoMoProtocol.ValidateIpn(value);
        var credential = await resolver.ResolveAsync(destination.SecretReference, ct);
        if (!MoMoProtocol.Matches(value.Signature, MoMoProtocol.IpnInput(credential.AccessKey, value), credential.SecretKey))
            throw new BillingException(401, "MOMO_IPN_SIGNATURE_INVALID");
        if (value.PartnerCode != destination.PartnerCode || value.OrderId != order.OrderId || value.RequestId != order.RequestId ||
            value.Amount != order.Amount || value.OrderInfo != order.OrderInfo || value.OrderType != "momo_wallet" || value.ExtraData != "")
            throw new BillingException(409, "MOMO_RESULT_MISMATCH");
        return new(value.PartnerCode!, value.OrderId!, value.RequestId!, value.Amount!.Value, value.TransId!.Value,
            value.ResultCode!.Value, value.ResponseTime!.Value);
    }
    // Verified against official Reverse & Refund documentation, 2026-10-04.
    // No refund response signature is documented: fixed HTTPS endpoint and exact correlation are mandatory.
    public async Task<MoMoRefundResult> RefundAsync(MoMoDestination destination, MoMoRefundOrder order, CancellationToken ct)
    {
        var credential = await resolver.ResolveAsync(destination.SecretReference, ct);
        using var response = await Post(destination, "/v2/gateway/api/refund", new {
            partnerCode = destination.PartnerCode, requestId = order.RequestId, orderId = order.OrderId,
            amount = order.Amount, transId = order.OriginalTransId, description = order.Description, lang = "vi",
            signature = MoMoProtocol.Sign(MoMoProtocol.RefundInput(credential.AccessKey,destination.PartnerCode,order),credential.SecretKey)
        },ct);
        var root = response.RootElement;
        Match(destination,new MoMoOrder(order.RequestId,order.OrderId,order.Amount,""),Text(root,"partnerCode",50),
            Text(root,"orderId",150),Text(root,"requestId",50),Long(root,"amount"),Long(root,"responseTime"));
        return new(destination.PartnerCode,order.OrderId,order.Amount,Long(root,"transId"),Int(root,"resultCode"),Long(root,"responseTime"));
    }
    public async Task<MoMoRefundResult> QueryRefundAsync(MoMoDestination destination, MoMoRefundOrder order, CancellationToken ct)
    {
        var credential=await resolver.ResolveAsync(destination.SecretReference,ct);
        var requestId=Guid.NewGuid().ToString("N");
        using var response=await Post(destination,"/v2/gateway/api/refund/query",new {
            partnerCode=destination.PartnerCode,requestId,orderId=order.OrderId,lang="vi",
            signature=MoMoProtocol.Sign(MoMoProtocol.QueryInput(credential.AccessKey,destination.PartnerCode,order.OrderId,requestId),credential.SecretKey)
        },ct);
        var root=response.RootElement;
        if(Text(root,"partnerCode",50)!=destination.PartnerCode || Text(root,"orderId",150)!=order.OrderId ||
            Text(root,"requestId",50)!=requestId || Long(root,"responseTime")<=0)
            throw new BillingException(502,"MOMO_REFUND_RESULT_MISMATCH");
        var code=Int(root,"resultCode");
        if(code!=0) return new(destination.PartnerCode,order.OrderId,order.Amount,0,code,Long(root,"responseTime"));
        if(!root.TryGetProperty("refundTrans",out var list) || list.ValueKind!=JsonValueKind.Array)
            throw new BillingException(502,"MOMO_REFUND_RESULT_INVALID");
        var matches=list.EnumerateArray().Where(x=>Text(x,"orderId",150)==order.OrderId).ToArray();
        if(matches.Length!=1 || Long(matches[0],"amount")!=order.Amount)
            throw new BillingException(502,"MOMO_REFUND_RESULT_MISMATCH");
        var entry=matches[0];
        return new(destination.PartnerCode,order.OrderId,order.Amount,Long(entry,"transId"),Int(entry,"resultCode"),Long(entry,"createdTime"));
    }

    private async Task<JsonDocument> Post(MoMoDestination destination, string path, object body, CancellationToken ct)
    {
        if (destination.Endpoint.Scheme != "https" || destination.Endpoint.AbsoluteUri is not ("https://test-payment.momo.vn/" or "https://payment.momo.vn/"))
            throw new BillingException(503, "MOMO_ENDPOINT_INVALID");
        try
        {
            using var response = await http.PostAsJsonAsync(new Uri(destination.Endpoint, path), body, ct);
            if (!response.IsSuccessStatusCode) throw new BillingException(502, "MOMO_HTTP_ERROR");
            var json = await response.Content.ReadAsStringAsync(ct);
            if (json.Length > 65536) throw new BillingException(502, "MOMO_RESPONSE_INVALID");
            var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 16 });
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                document.RootElement.EnumerateObject().Select(x => x.Name).Distinct(StringComparer.Ordinal).Count() != document.RootElement.EnumerateObject().Count())
            { document.Dispose(); throw new BillingException(502, "MOMO_RESPONSE_INVALID"); }
            return document;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new BillingException(503, "MOMO_TIMEOUT"); }
        catch (HttpRequestException) { throw new BillingException(502, "MOMO_UNAVAILABLE"); }
        catch (JsonException) { throw new BillingException(502, "MOMO_RESPONSE_INVALID"); }
        // Never log/copy raw provider response, HttpRequestException text or credentials.
    }
    private static void Match(MoMoDestination destination, MoMoOrder order, string partner, string id, string request, long amount, long time)
    {
        if (partner != destination.PartnerCode || id != order.OrderId || request != order.RequestId || amount != order.Amount || time <= 0)
            throw new BillingException(502, "MOMO_RESULT_MISMATCH");
    }
    private static string Text(JsonElement root, string key, int max, bool empty = false)
    {
        if (!root.TryGetProperty(key, out var value) || value.ValueKind != JsonValueKind.String) throw new BillingException(502, "MOMO_RESPONSE_INVALID");
        var text = value.GetString()!;
        if (text.Length > max || (!empty && text.Length == 0) || text.Any(char.IsControl)) throw new BillingException(502, "MOMO_RESPONSE_INVALID");
        return text;
    }
    private static long Long(JsonElement root, string key)
    { if (!root.TryGetProperty(key, out var value) || value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var number)) throw new BillingException(502, "MOMO_RESPONSE_INVALID"); return number; }
    private static int Int(JsonElement root, string key)
    { var value = Long(root, key); if (value < int.MinValue || value > int.MaxValue) throw new BillingException(502, "MOMO_RESPONSE_INVALID"); return (int)value; }
}
