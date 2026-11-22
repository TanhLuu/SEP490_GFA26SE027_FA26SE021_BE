using BizConnect.CommunityEvent.Domain.Exceptions;

namespace BizConnect.CommunityEvent.Domain.Rules;
public static class InputValidation
{
    public static void Require(bool condition, string code, string field)
    {
        if (!condition)
            throw new InputValidationException(code, field);
    }

    public static string? Text(string? value, int maximum, string field, bool required = false, bool multiline = false)
    {
        var clean = value?.Trim();
        Require(!(required && string.IsNullOrEmpty(clean)) && (clean is null || clean.Length <= maximum && !clean.Any(c => char.IsControl(c) && !(multiline && c is '\r' or '\n' or '\t'))), "COMMUNITY_TEXT_INVALID", field);
        return string.IsNullOrEmpty(clean) ? null : clean;
    }
}
