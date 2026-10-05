using BizConnect.PlatformTenant.Domain.Exceptions;

namespace BizConnect.PlatformTenant.Domain.Common;

internal static class Guard
{
    public static string Required(string? value, int maxLength, string fieldName)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new DomainValidationException($"{fieldName} is required.");
        }

        if (normalized.Length > maxLength)
        {
            throw new DomainValidationException(
                $"{fieldName} must not exceed {maxLength} characters.");
        }

        return normalized;
    }

    public static string Required(string? value, string fieldName)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new DomainValidationException($"{fieldName} is required.");
        }

        return normalized;
    }

    public static string? Optional(string? value)
    {
        var normalized = value?.Trim();
        return string.IsNullOrEmpty(normalized) ? null : normalized;
    }

    public static string? Optional(string? value, int maxLength, string fieldName)
    {
        var normalized = Optional(value);
        if (normalized?.Length > maxLength)
        {
            throw new DomainValidationException(
                $"{fieldName} must not exceed {maxLength} characters.");
        }

        return normalized;
    }

    public static void NotEmpty(Guid value, string fieldName)
    {
        if (value == Guid.Empty)
        {
            throw new DomainValidationException($"{fieldName} must be a non-empty UUID.");
        }
    }

    public static TEnum Defined<TEnum>(TEnum value, string fieldName)
        where TEnum : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            throw new DomainValidationException($"{fieldName} has an unsupported value.");
        }

        return value;
    }
}
