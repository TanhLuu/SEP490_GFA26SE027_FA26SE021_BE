using BizConnect.BillingPayment.Application.Finance;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Payments;

namespace BizConnect.BillingPayment.Infrastructure.Payments;

// Official captureWallet v2 protocol; no URL-encoding of the canonical UTF-8 HMAC input.
// https://developers.momo.vn/v3/docs/payment/api/wallet/onetime/
// https://developers.momo.vn/v3/docs/payment/api/payment-api/query/
public static class MoMoProtocol
{
    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
    public static string CreateInput(string access, MoMoDestination destination, MoMoOrder order) =>
        $"accessKey={access}&amount={Number(order.Amount)}&extraData=&ipnUrl={destination.IpnUrl.AbsoluteUri}&orderId={order.OrderId}&orderInfo={order.OrderInfo}&partnerCode={destination.PartnerCode}&redirectUrl={destination.RedirectUrl.AbsoluteUri}&requestId={order.RequestId}&requestType=captureWallet";
    public static string RefundInput(string access, string partner, MoMoRefundOrder order) =>
        $"accessKey={access}&amount={Number(order.Amount)}&description={order.Description}&orderId={order.OrderId}&partnerCode={partner}&requestId={order.RequestId}&transId={Number(order.OriginalTransId)}";
    public static string QueryInput(string access, string partner, string order, string request) =>
        $"accessKey={access}&orderId={order}&partnerCode={partner}&requestId={request}";
    public static string IpnInput(string access, MoMoIpn value) =>
        $"accessKey={access}&amount={Number(value.Amount!.Value)}&extraData={value.ExtraData}&message={value.Message}&orderId={value.OrderId}&orderInfo={value.OrderInfo}&orderType={value.OrderType}&partnerCode={value.PartnerCode}&payType={value.PayType}&requestId={value.RequestId}&responseTime={Number(value.ResponseTime!.Value)}&resultCode={Number(value.ResultCode!.Value)}&transId={Number(value.TransId!.Value)}";
    public static string CreateResponseInput(string access, string partner, string order, string request, long amount,
        string message, string payUrl, long time, int code) =>
        $"accessKey={access}&amount={Number(amount)}&message={message}&orderId={order}&partnerCode={partner}&payUrl={payUrl}&requestId={request}&responseTime={Number(time)}&resultCode={Number(code)}";
    public static string Sign(string input, string secret) =>
        Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(input))).ToLowerInvariant();
    public static bool Matches(string? supplied, string input, string secret)
    {
        if (supplied is not { Length: 64 }) return false;
        try
        {
            var candidate = Convert.FromHexString(supplied);
            var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(input));
            return CryptographicOperations.FixedTimeEquals(candidate, expected);
        }
        catch (FormatException) { return false; }
    }
    public static void ValidateIpn(MoMoIpn value)
    {
        static bool Text(string? s, int max, bool empty = false) =>
            s is not null && s.Length <= max && (empty || s.Length > 0) && !s.Any(char.IsControl);
        if (!Text(value.PartnerCode, 50) || !Text(value.OrderId, 150) || !Text(value.RequestId, 50) ||
            !Text(value.OrderInfo, 255) || !Text(value.OrderType, 50) || !Text(value.PayType, 50, true) ||
            !Text(value.Message, 1000, true) || !Text(value.ExtraData, 1000, true) ||
            value.Amount is null or <= 0 || value.TransId is null or < 0 || value.ResultCode is null ||
            value.ResponseTime is null or <= 0 || !Text(value.Signature, 64))
            throw new BillingException(400, "INVALID_MOMO_IPN");
    }
}
