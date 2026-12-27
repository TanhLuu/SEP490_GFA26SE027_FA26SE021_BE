namespace BizConnect.Gateway.Security;

public static class PublicProxyHeaderPolicy
{
    public static void ForwardClientIp(HttpContext context)
    {
        // Sanitize has removed ALL caller-supplied forwarding headers. Forward only the address
        // CallerAddress resolved; downstream trusts this header only from configured proxies.
        var address = context.Connection.RemoteIpAddress;
        if (address is not null)
            context.Request.Headers["X-Forwarded-For"] = address.IsIPv4MappedToIPv6
                ? address.MapToIPv4().ToString() : address.ToString();
    }
    public static void Sanitize(IHeaderDictionary headers, bool preserveWebSocketUpgrade = false)
    {
        RemoveHopByHop(headers, preserveWebSocketUpgrade);
        // Exact names verified against the separate Notification internal contract;
        // public user traffic must never carry or synthesize producer credentials.
        headers.Remove("X-IAM-Delivery-KeyId");
        headers.Remove("X-IAM-Delivery-Credential");
        headers.Remove("X-Role");
        headers.Remove("X-Tenant");
        headers.Remove("X-Permission");
        headers.Remove("X-Permissions");
        headers.Remove("X-Tenant-Id");
        headers.Remove("X-Account-Id");
        headers.Remove("X-Forwarded-Authorization");

        // Proxy and caller claims about the address stop here, already read by CallerAddress.
        // The resolved address is added separately.
        foreach (var header in new[] { "Forwarded", "X-Forwarded-For", "X-Forwarded-Proto", "X-Forwarded-Host",
            "X-Original-For", "X-Original-Proto", "X-Real-Ip", "CF-Connecting-IP", "CF-Connecting-IPv6", "True-Client-IP" })
            headers.Remove(header);
    }

    public static void SanitizeResponse(IHeaderDictionary headers, bool preserveWebSocketUpgrade = false)
    {
        RemoveHopByHop(headers, preserveWebSocketUpgrade);
        // Downstream CORS cannot widen the Gateway browser policy. This runs
        // before the outer CORS middleware writes its own approved response.
        foreach (var header in new[] { "Access-Control-Allow-Origin", "Access-Control-Allow-Credentials",
            "Access-Control-Allow-Methods", "Access-Control-Allow-Headers", "Access-Control-Expose-Headers",
            "Access-Control-Max-Age" }) headers.Remove(header);
    }

    private static void RemoveHopByHop(IHeaderDictionary headers, bool preserveWebSocketUpgrade)
    {
        // Controlled Ocelot tests proved these leaked across hops. Transport
        // framing is managed by ASP.NET/HttpClient, never blindly copied.
        foreach (var connection in headers.Connection.ToArray())
            foreach (var nominated in (connection ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                if (!preserveWebSocketUpgrade || !nominated.Equals("Upgrade", StringComparison.OrdinalIgnoreCase))
                    headers.Remove(nominated);
        foreach (var header in new[] { "Connection", "Keep-Alive", "Proxy-Connection", "Proxy-Authenticate",
            "Proxy-Authorization", "TE", "Trailer", "Transfer-Encoding", "Upgrade" }) headers.Remove(header);
        // Only a validated WebSocket request (or its 101 response) may keep upgrade framing.
        // Normalize it instead of forwarding arbitrary Connection tokens across hops.
        if (preserveWebSocketUpgrade)
        {
            headers.Connection = "Upgrade";
            headers.Upgrade = "websocket";
        }
    }
}
