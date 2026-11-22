namespace BizConnect.B2BNetworking.Domain.Rules;

public static class DomainEnum
{
    /// <summary>Parses an exact enum name from request text; anything else is the caller's rule violation.</summary>
    public static bool TryParse<T>(string? value, out T result) where T : struct, Enum =>
        Enum.TryParse(value, false, out result) && Enum.IsDefined(result) && value == result.ToString();
}
