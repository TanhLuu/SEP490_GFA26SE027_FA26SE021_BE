namespace BizConnect.Gateway.Security;

public static class PublicInternalApiBoundary
{
    public static IReadOnlyList<string> Segments(PathString path)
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
        return segments;
    }

    public static bool IsBlocked(PathString path)
    {
        var segments = Segments(path);
        // All configured families are public client entry points. Machine APIs
        // remain on their private service addresses, including future families.
        return segments.Any(segment => segment.StartsWith("bizconnect.", StringComparison.OrdinalIgnoreCase))
            || segments.Count >= 2 && segments[1].Equals("internal", StringComparison.OrdinalIgnoreCase)
            || segments.Count >= 3 && segments[1].Equals("api", StringComparison.OrdinalIgnoreCase)
               && segments[2].Equals("internal", StringComparison.OrdinalIgnoreCase);
    }
}
