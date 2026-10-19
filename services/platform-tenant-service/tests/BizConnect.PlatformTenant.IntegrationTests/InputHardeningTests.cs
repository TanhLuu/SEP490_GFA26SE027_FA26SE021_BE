using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Xunit;
namespace BizConnect.PlatformTenant.IntegrationTests;
// Domain-only checks; no database or shared fixture is used.
public sealed class InputHardeningTests
{
    [Theory]
    [InlineData("abc")] [InlineData("+84901234567")] [InlineData("9012345678")]
    public void AssociationPhoneHasSameFormatAsAccounts(string phone) => Assert.Throws<DomainValidationException>(() => ProfileValidation.Phone(phone));
    [Fact]
    public void ProfileTimestampAlwaysAdvancesAtDatabasePrecision()
    {
        var now = DateTimeOffset.UtcNow;
        var profile = Domain.Entities.TenantProfile.CreateInitial(Guid.NewGuid(), "Name", null, null, null, null, now);
        var original = profile.UpdatedAt;
        profile.Update("Changed", null, null, null, null, null, now);
        Assert.True(profile.UpdatedAt > original); Assert.Equal(0, profile.UpdatedAt.UtcTicks % 10);
    }
    [Fact]
    public void OptionalFieldsStayOptionalAndEmailIsChecked()
    {
        Assert.Null(ProfileValidation.Phone(" ")); Assert.Equal("0901234567", ProfileValidation.Phone("0901234567"));
        Assert.Null(ProfileValidation.Email(null)); Assert.Throws<DomainValidationException>(() => ProfileValidation.Email("not-an-email"));
        Assert.Throws<DomainValidationException>(() => ProfileValidation.Text(new string('a', 4001), 4000, "Description", multiline: true));
    }
}
