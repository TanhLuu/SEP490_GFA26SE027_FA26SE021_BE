namespace BizConnect.Gateway.Security;

public static class PrivateMessageUploadPolicy
{
    public const long MaxBytes = 55 * 1024 * 1024;

    public static bool IsUpload(PathString path, string method)
    {
        if (!HttpMethods.IsPost(method)) return false;
        var segments = PublicInternalApiBoundary.Segments(path);
        return segments.Count == 9
            && segments[0].Equals("b2b-networking", StringComparison.OrdinalIgnoreCase)
            && segments[1].Equals("api", StringComparison.OrdinalIgnoreCase)
            && segments[2].Equals("companies", StringComparison.OrdinalIgnoreCase)
            && Guid.TryParse(segments[3], out _)
            && segments[4].Equals("b2b", StringComparison.OrdinalIgnoreCase)
            && segments[5].Equals("conversations", StringComparison.OrdinalIgnoreCase)
            && Guid.TryParse(segments[6], out _)
            && segments[7].Equals("messages", StringComparison.OrdinalIgnoreCase)
            && segments[8].Equals("files", StringComparison.OrdinalIgnoreCase);
    }
}
