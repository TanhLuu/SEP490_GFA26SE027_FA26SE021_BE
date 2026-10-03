namespace BizConnect.Gateway.Security;

public static class NotificationInternalApiBoundary
{
    public static bool IsBlocked(PathString path)
    {
        // ASP.NET decodes paths except escaped separators. Normalize these and
        // dot segments so equivalent paths cannot bypass the known boundary.
        var value = Uri.UnescapeDataString(path.Value ?? string.Empty).Replace('\\', '/');
        var segments = new List<string>();
        foreach (var segment in value.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment == ".") continue;
            if (segment == "..")
            {
                if (segments.Count > 0) segments.RemoveAt(segments.Count - 1);
                continue;
            }
            segments.Add(segment);
        }
        return segments.Count >= 3
            && segments[0].Equals("notification", StringComparison.OrdinalIgnoreCase)
            && segments[1].Equals("api", StringComparison.OrdinalIgnoreCase)
            && segments[2].Equals("internal", StringComparison.OrdinalIgnoreCase);
    }
}
