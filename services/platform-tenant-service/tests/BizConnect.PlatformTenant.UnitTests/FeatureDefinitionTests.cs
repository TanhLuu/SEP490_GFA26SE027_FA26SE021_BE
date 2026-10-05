using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

public sealed class FeatureDefinitionTests
{
    [Fact]
    public void Create_WithValidValues_CreatesFeature()
    {
        var feature = FeatureDefinition.Create(
            "AI_ASSISTANT",
            "AI Assistant",
            null,
            CatalogStatus.ACTIVE);

        Assert.NotEqual(Guid.Empty, feature.FeatureId);
        Assert.Equal("AI_ASSISTANT", feature.Code);
    }

    [Theory]
    [InlineData(null, "Feature")]
    [InlineData("", "Feature")]
    [InlineData("FEATURE", null)]
    [InlineData("FEATURE", "   ")]
    public void Create_WithEmptyCodeOrName_Throws(string? code, string? name)
    {
        Assert.Throws<DomainValidationException>(() => FeatureDefinition.Create(
            code,
            name,
            null,
            CatalogStatus.ACTIVE));
    }
}
