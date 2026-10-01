using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

public sealed class TenantSettingTests
{
    [Theory]
    [InlineData("true")]
    [InlineData("FALSE")]
    public void Create_BooleanWithValidValue_Succeeds(string value)
    {
        var setting = Create(value, TenantSettingValueType.BOOLEAN);

        Assert.Equal(TenantSettingValueType.BOOLEAN, setting.ValueType);
    }

    [Theory]
    [InlineData("12.50")]
    [InlineData("-42")]
    public void Create_NumberWithValidValue_Succeeds(string value)
    {
        var setting = Create(value, TenantSettingValueType.NUMBER);

        Assert.Equal(TenantSettingValueType.NUMBER, setting.ValueType);
    }

    [Fact]
    public void Create_JsonWithValidValue_Succeeds()
    {
        var setting = Create("{\"enabled\":true}", TenantSettingValueType.JSON);

        Assert.Equal(TenantSettingValueType.JSON, setting.ValueType);
    }

    [Theory]
    [InlineData("not-bool", TenantSettingValueType.BOOLEAN)]
    [InlineData("12x", TenantSettingValueType.NUMBER)]
    [InlineData("{broken", TenantSettingValueType.JSON)]
    public void Create_InvalidTypedValue_Throws(
        string value,
        TenantSettingValueType type)
    {
        Assert.Throws<DomainValidationException>(() => Create(value, type));
    }

    [Fact]
    public void Create_SensitiveKey_Throws()
    {
        Assert.Throws<DomainValidationException>(() => TenantSetting.Create(
            Guid.NewGuid(),
            "payment_api_secret",
            "value",
            TenantSettingValueType.STRING,
            DateTimeOffset.UtcNow));
    }

    private static TenantSetting Create(string value, TenantSettingValueType type) =>
        TenantSetting.Create(
            Guid.NewGuid(),
            "workspace.option",
            value,
            type,
            DateTimeOffset.UtcNow);
}
