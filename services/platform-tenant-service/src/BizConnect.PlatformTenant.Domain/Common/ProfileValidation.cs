using System.Net.Mail;
using BizConnect.PlatformTenant.Domain.Exceptions;

namespace BizConnect.PlatformTenant.Domain.Common;

public static class ProfileValidation
{
    public static DateTimeOffset Timestamp(DateTimeOffset value) => new(value.UtcTicks - value.UtcTicks % 10, TimeSpan.Zero);
    public static DateTimeOffset NextTimestamp(DateTimeOffset current, DateTimeOffset now) =>
        Timestamp(now) > current ? Timestamp(now) : current.AddTicks(10);
    public static string? Text(string? input, int maximum, string field, bool required = false, bool multiline = false)
    {
        var text = Guard.Optional(input);
        if (required && text is null || text is not null && (text.Length > maximum ||
            text.Any(c => char.IsControl(c) && !(multiline && c is '\r' or '\n' or '\t'))))
            throw new DomainValidationException($"{field} is invalid.") { Field = char.ToLowerInvariant(field[0]) + field[1..] };
        return text;
    }
    public static string? Email(string? input, bool required = false)
    {
        var value = Text(input, 320, "ContactEmail", required);
        if (value is not null && (!MailAddress.TryCreate(value, out var mail) || mail.Address != value || !mail.Host.Contains('.')))
            throw new DomainValidationException("ContactEmail is invalid.") { Field = "contactEmail" };
        return value;
    }
    public static string? Phone(string? input)
    {
        var value = Text(input, 10, "ContactPhone");
        if (value is not null && (value.Length != 10 || value[0] != '0' || !value.All(char.IsAsciiDigit)))
            throw new DomainValidationException("ContactPhone is invalid.") { Field = "contactPhone" };
        return value;
    }
}
