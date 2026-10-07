namespace BizConnect.CommunityEvent.Domain.Content;

public sealed class ContentStateException : Exception;

internal static class ContentRules
{
    public static void Id(Guid id)
    {
        if (id == Guid.Empty) throw new ArgumentException("A non-empty identifier is required.");
    }

    public static string Text(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > max)
            throw new ArgumentException("Content text is missing or exceeds its limit.");
        return value;
    }

    public static void OptionalText(string? value, int max)
    {
        if (value?.Length > max) throw new ArgumentException("Content text exceeds its limit.");
    }
}
