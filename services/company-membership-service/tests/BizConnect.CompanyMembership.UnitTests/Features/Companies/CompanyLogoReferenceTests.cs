using BizConnect.CompanyMembership.Application.Features.Companies;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies;

// The stored logo reference "{objectKey}#{sha256}" written by the logo upload.
public sealed class CompanyLogoReferenceTests
{
    private static readonly string Checksum = new('a', 64);

    [Fact]
    public void Stored_reference_is_split_into_key_and_checksum()
    {
        var file = CompanyLogo.Stored($"logo-0123-x.bin#{Checksum}");

        Assert.NotNull(file);
        Assert.Equal("logo-0123-x.bin", file.Value.Key);
        Assert.Equal(Checksum, file.Value.Checksum);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://cdn.example.com/logo.png")]
    [InlineData("logo-0123-x.bin")]
    [InlineData("registration-0123-x.bin#aaaa")]
    public void Other_values_are_not_a_stored_logo(string? reference) => Assert.Null(CompanyLogo.Stored(reference));
}
