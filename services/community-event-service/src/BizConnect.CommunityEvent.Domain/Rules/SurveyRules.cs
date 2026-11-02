using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.Rules;
internal static class SurveyRules
{
    public static void Id(Guid id)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Invalid identifier.");
    }

    public static string Text(string? text, int limit)
    {
        InputValidation.Text(text, limit, "questions", required: true, multiline: true);
        return text!.Trim();
    }
}
