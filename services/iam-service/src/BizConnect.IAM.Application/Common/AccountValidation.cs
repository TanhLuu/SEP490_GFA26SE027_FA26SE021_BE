using System.Net.Mail;

namespace BizConnect.IAM.Application.Common;

public static class AccountValidation
{
    public static string Email(string? input)
    {
        var email = input?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(email) || email.Length > 320 ||
            !MailAddress.TryCreate(email, out var address) || address.Address != email ||
            email.Contains('\r') || email.Contains('\n'))
            throw new IamException("INVALID_EMAIL");
        return email;
    }

    public static (string DisplayName, string? Phone) Profile(string? displayName, string? phone)
    {
        var name = displayName?.Trim();
        var normalizedPhone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 150 || name.Any(char.IsControl))
            throw new IamException("INVALID_DISPLAY_NAME");
        if (normalizedPhone is not null && (normalizedPhone.Length != 10 || normalizedPhone[0] != '0' || !normalizedPhone.All(char.IsAsciiDigit)))
            throw new IamException("INVALID_PHONE");
        return (name, normalizedPhone);
    }

    public static void Token(string? token)
    {
        if (token is null || token.Length != 43 ||
            token.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '_')))
            throw new IamException("INVALID_ACTION_TOKEN");
    }
}

public sealed class PasswordPolicy(PasswordPolicyOptions options)
{
    public void Validate(string? password)
    {
        if (password is null || password.Length < options.MinimumLength) throw new IamException("PASSWORD_TOO_SHORT");
        if (password.Length > options.MaximumLength) throw new IamException("PASSWORD_TOO_LONG");
        if (options.RequireUppercase && !password.Any(c => c is >= 'A' and <= 'Z')) throw new IamException("PASSWORD_REQUIRES_UPPERCASE");
        if (options.RequireLowercase && !password.Any(c => c is >= 'a' and <= 'z')) throw new IamException("PASSWORD_REQUIRES_LOWERCASE");
        if (options.RequireDigit && !password.Any(c => c is >= '0' and <= '9')) throw new IamException("PASSWORD_REQUIRES_DIGIT");
        if (options.RequireNonAlphanumeric && !password.Any(c => !char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c))) throw new IamException("PASSWORD_REQUIRES_NON_ALPHANUMERIC");
    }

    public void ValidateVerificationInput(string? password)
    {
        if (password is null || password.Length > PasswordPolicyOptions.InputMaximumLength)
            throw new IamException("CURRENT_PASSWORD_INVALID");
    }
}
