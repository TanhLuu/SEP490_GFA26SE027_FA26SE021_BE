namespace BizConnect.CommunityEvent.Domain.Rules;
// Query strings and external string boundaries must use the exact persisted names, never numeric aliases.
public static class EnumText
{
    public static bool IsDefined<T>(string text)
        where T : struct, Enum => Enum.TryParse<T>(text, out var value) && Enum.IsDefined(value) && value.ToString() == text;
    public static T Parse<T>(string text)
        where T : struct, Enum => IsDefined<T>(text) ? Enum.Parse<T>(text) : throw new ArgumentException("Invalid " + typeof(T).Name + ".");
}
