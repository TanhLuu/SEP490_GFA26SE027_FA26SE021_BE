using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using System.Globalization;
using System.Text.Json;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class TenantSetting
{
    private TenantSetting()
    {
    }

    public Guid TenantSettingId { get; private set; }

    public Guid TenantId { get; private set; }

    public string SettingKey { get; private set; } = string.Empty;

    public string SettingValue { get; private set; } = string.Empty;

    public TenantSettingValueType ValueType { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public Tenant Tenant { get; private set; } = null!;

    public static TenantSetting Create(
        Guid tenantId,
        string? settingKey,
        string? settingValue,
        TenantSettingValueType valueType,
        DateTimeOffset updatedAt)
    {
        Guard.NotEmpty(tenantId, nameof(TenantId));
        var key = Guard.Required(settingKey, 120, nameof(SettingKey));
        ValidateNotSensitive(key);
        var value = Guard.Required(settingValue, nameof(SettingValue));
        var type = Guard.Defined(valueType, nameof(ValueType));
        ValidateValue(value, type);
        return new TenantSetting
        {
            TenantSettingId = Guid.NewGuid(),
            TenantId = tenantId,
            SettingKey = key,
            SettingValue = value,
            ValueType = type,
            UpdatedAt = updatedAt.ToUniversalTime()
        };
    }

    public void Update(
        string? settingValue,
        TenantSettingValueType valueType,
        DateTimeOffset updatedAt)
    {
        var value = Guard.Required(settingValue, nameof(SettingValue));
        var type = Guard.Defined(valueType, nameof(ValueType));
        ValidateValue(value, type);
        SettingValue = value;
        ValueType = type;
        UpdatedAt = updatedAt.ToUniversalTime();
    }

    private static void ValidateValue(string value, TenantSettingValueType valueType)
    {
        switch (valueType)
        {
            case TenantSettingValueType.STRING:
                return;
            case TenantSettingValueType.BOOLEAN when bool.TryParse(value, out _):
                return;
            case TenantSettingValueType.NUMBER when decimal.TryParse(
                value,
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out _):
                return;
            case TenantSettingValueType.JSON:
                try
                {
                    using var _ = JsonDocument.Parse(value);
                    return;
                }
                catch (JsonException exception)
                {
                    throw new DomainValidationException(
                        "SettingValue must contain valid JSON.",
                        exception);
                }
            default:
                throw new DomainValidationException(
                    $"SettingValue is invalid for ValueType {valueType}.");
        }
    }

    private static void ValidateNotSensitive(string settingKey)
    {
        string[] forbiddenFragments =
        [
            "password", "secret", "token", "credential", "api_key", "apikey",
            "card_number", "payment_credential"
        ];
        if (forbiddenFragments.Any(fragment =>
            settingKey.Contains(fragment, StringComparison.OrdinalIgnoreCase)))
        {
            throw new DomainValidationException(
                "TenantSetting cannot store secrets or payment credentials.");
        }
    }
}
