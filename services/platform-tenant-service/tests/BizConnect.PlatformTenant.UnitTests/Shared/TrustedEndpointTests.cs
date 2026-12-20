using BizConnect.Http;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Shared;

public sealed class TrustedEndpointTests
{
    private static readonly TrustedEndpointOptions DevelopmentLocalHttp = new()
    {
        AllowLocalHttp = true,
        IsDevelopment = true,
        LocalHosts = ["ai-service", "company-membership-service"]
    };

    [Theory]
    [InlineData("https://notification-service/", "notification-service")]
    [InlineData("https://notification-service:8080/", "notification-service:8080")]
    [InlineData("HTTPS://Notification-Service/", "notification-service")]
    [InlineData("https://notification-service:8443/", "NOTIFICATION-SERVICE:8443")]
    public void HttpsWithTheAllowedAuthorityIsAccepted(string baseUrl, string allowedAuthority)
    {
        Assert.True(TrustedEndpoint.TryResolve(baseUrl, allowedAuthority, TrustedEndpointOptions.HttpsOnly, out var uri, out var failure));
        Assert.Equal(TrustedEndpointFailure.None, failure);
        Assert.True(uri.IsAbsoluteUri);
        Assert.Equal(Uri.UriSchemeHttps, uri.Scheme);
        Assert.Equal("/", uri.AbsolutePath);
    }

    [Theory]
    [InlineData("http://notification-service/")]
    [InlineData("http://localhost:8080/")]
    [InlineData("http://127.0.0.1:8080/")]
    [InlineData("ftp://notification-service/")]
    [InlineData("file:///etc/passwd")]
    public void NonHttpsSchemesAreRejectedWithoutTheDevelopmentOptIn(string baseUrl)
    {
        Assert.False(TrustedEndpoint.TryResolve(baseUrl, "notification-service", TrustedEndpointOptions.HttpsOnly, out _, out var failure));
        Assert.Equal(TrustedEndpointFailure.Scheme, failure);
    }

    [Fact]
    public void PlainHttpIsRejectedInDevelopmentWhenTheCallerDidNotOptIn()
    {
        var options = new TrustedEndpointOptions { IsDevelopment = true, LocalHosts = ["ai-service"] };

        Assert.False(TrustedEndpoint.TryResolve("http://localhost:8080/", "localhost:8080", options, out _, out var failure));
        Assert.False(TrustedEndpoint.TryResolve("http://ai-service:8000/", "ai-service:8000", options, out _));
        Assert.Equal(TrustedEndpointFailure.Scheme, failure);
    }

    [Fact]
    public void PlainHttpIsRejectedWhenDevelopmentIsFalseEvenWithTheOptIn()
    {
        var options = new TrustedEndpointOptions { AllowLocalHttp = true, IsDevelopment = false, LocalHosts = ["ai-service"] };

        Assert.False(TrustedEndpoint.TryResolve("http://localhost:8080/", "localhost:8080", options, out _, out var failure));
        Assert.Equal(TrustedEndpointFailure.Scheme, failure);
    }

    [Theory]
    [InlineData("http://localhost:8080/", "localhost:8080")]
    [InlineData("http://127.0.0.1:8080/", "127.0.0.1:8080")]
    [InlineData("http://ai-service:8000/", "ai-service:8000")]
    [InlineData("http://company-membership-service:8080/", "company-membership-service:8080")]
    public void PlainHttpIsAllowedInDevelopmentOnLoopbackAndListedLocalHosts(string baseUrl, string allowedAuthority)
    {
        Assert.True(TrustedEndpoint.TryResolve(baseUrl, allowedAuthority, DevelopmentLocalHttp, out var uri, out var failure));
        Assert.Equal(TrustedEndpointFailure.None, failure);
        Assert.Equal(Uri.UriSchemeHttp, uri.Scheme);
    }

    [Theory]
    [InlineData("http://iam-service:8443/", "iam-service:8443")]
    [InlineData("http://platform-tenant-service:8080/", "platform-tenant-service:8080")]
    [InlineData("http://example.com/", "example.com")]
    public void PlainHttpIsRejectedInDevelopmentForHostsNotListedAsLocal(string baseUrl, string allowedAuthority)
    {
        Assert.False(TrustedEndpoint.TryResolve(baseUrl, allowedAuthority, DevelopmentLocalHttp, out _, out var failure));
        Assert.Equal(TrustedEndpointFailure.Scheme, failure);
    }

    [Theory]
    [InlineData("https://svc/prefix")]
    [InlineData("https://svc/prefix/")]
    [InlineData("https://svc/api/")]
    public void NonRootPathsAreRejected(string baseUrl)
    {
        Assert.False(TrustedEndpoint.TryResolve(baseUrl, "svc", TrustedEndpointOptions.HttpsOnly, out _, out var failure));
        Assert.Equal(TrustedEndpointFailure.Path, failure);
    }

    [Fact]
    public void NonRootPathIsAllowedWhenTheCallerDidNotRequireARootPath()
    {
        var options = new TrustedEndpointOptions { RequireAllowedAuthority = false, RequireRootPath = false };

        Assert.True(TrustedEndpoint.TryResolve("https://svc/prefix/", null, options, out var uri, out var failure));
        Assert.Equal(TrustedEndpointFailure.None, failure);
        Assert.Equal("/prefix/", uri.AbsolutePath);
    }

    [Fact]
    public void UserInfoIsRejected()
    {
        Assert.False(TrustedEndpoint.TryResolve("https://user:secret@svc/", "svc", TrustedEndpointOptions.HttpsOnly, out _, out var failure));
        Assert.Equal(TrustedEndpointFailure.UserInfo, failure);
        Assert.False(TrustedEndpoint.TryResolve("https://user@svc/", "svc", TrustedEndpointOptions.HttpsOnly, out _));
        // The authority of a URL with user-info does not match the allowlist either.
        Assert.True(TrustedEndpoint.TryResolve("https://user:secret@svc/", "svc", new TrustedEndpointOptions { RejectUserInfo = false }, out _));
    }

    [Fact]
    public void QueryIsRejected()
    {
        Assert.False(TrustedEndpoint.TryResolve("https://svc/?a=1", "svc", TrustedEndpointOptions.HttpsOnly, out _, out var failure));
        Assert.Equal(TrustedEndpointFailure.Query, failure);
        Assert.True(TrustedEndpoint.TryResolve("https://svc/?a=1", "svc", new TrustedEndpointOptions { RejectQuery = false }, out _));
    }

    [Fact]
    public void FragmentIsRejected()
    {
        Assert.False(TrustedEndpoint.TryResolve("https://svc/#section", "svc", TrustedEndpointOptions.HttpsOnly, out _, out var failure));
        Assert.Equal(TrustedEndpointFailure.Fragment, failure);
        Assert.True(TrustedEndpoint.TryResolve("https://svc/#section", "svc", new TrustedEndpointOptions { RejectFragment = false }, out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("other-service")]
    [InlineData("svc:9999")]
    [InlineData(" svc")]
    public void MissingOrDifferentAllowedAuthorityIsRejected(string? allowedAuthority)
    {
        Assert.False(TrustedEndpoint.TryResolve("https://svc:8080/", allowedAuthority, TrustedEndpointOptions.HttpsOnly, out _, out var failure));
        Assert.Equal(TrustedEndpointFailure.Authority, failure);
    }

    [Fact]
    public void AllowedAuthorityCanBeOmittedWhenTheCallerHasNoAuthorityKey()
    {
        Assert.True(TrustedEndpoint.TryResolve("https://svc/", null, TrustedEndpointOptions.HttpsOnlyWithoutAuthority, out _, out var failure));
        Assert.Equal(TrustedEndpointFailure.None, failure);
        Assert.True(TrustedEndpoint.TryResolve("https://any-host/", "unrelated", TrustedEndpointOptions.HttpsOnlyWithoutAuthority, out _));
    }

    [Fact]
    public void CallersCanKeepTheStricterOrdinalAuthorityComparison()
    {
        var ordinal = new TrustedEndpointOptions { AuthorityComparison = StringComparison.Ordinal };

        Assert.False(TrustedEndpoint.TryResolve("https://svc/", "SVC", ordinal, out _, out var failure));
        Assert.Equal(TrustedEndpointFailure.Authority, failure);
        Assert.True(TrustedEndpoint.TryResolve("https://svc/", "SVC", TrustedEndpointOptions.HttpsOnly, out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("/relative/path")]
    [InlineData("relative")]
    [InlineData("not a url")]
    public void NonAbsoluteValuesAreRejected(string? baseUrl)
    {
        Assert.False(TrustedEndpoint.TryResolve(baseUrl, "svc", TrustedEndpointOptions.HttpsOnly, out _, out var failure));
        Assert.Equal(TrustedEndpointFailure.NotAbsoluteUri, failure);
    }

    [Fact]
    public void FailureReportsTheFirstFailingRuleInOrder()
    {
        // Scheme, then path, user-info, query, fragment, authority.
        Assert.Equal(TrustedEndpointFailure.Scheme, Resolve("http://u@svc/prefix?a=1#f", "svc"));
        Assert.Equal(TrustedEndpointFailure.Path, Resolve("https://u@svc/prefix?a=1#f", "svc"));
        Assert.Equal(TrustedEndpointFailure.UserInfo, Resolve("https://u@svc/?a=1#f", "svc"));
        Assert.Equal(TrustedEndpointFailure.Query, Resolve("https://svc/?a=1#f", "svc"));
        Assert.Equal(TrustedEndpointFailure.Fragment, Resolve("https://svc/#f", "svc"));
        Assert.Equal(TrustedEndpointFailure.Authority, Resolve("https://svc/", "other"));
    }

    private static TrustedEndpointFailure Resolve(string baseUrl, string allowedAuthority)
    {
        Assert.False(TrustedEndpoint.TryResolve(baseUrl, allowedAuthority, TrustedEndpointOptions.HttpsOnly, out _, out var failure));
        return failure;
    }
}
