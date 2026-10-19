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
        InputValidation.Text(value, max, "content", required: true, multiline: true);
        return value!;
    }

    public static void OptionalText(string? value, int max)
    {
        InputValidation.Text(value, max, "content", multiline: true);
    }
}
