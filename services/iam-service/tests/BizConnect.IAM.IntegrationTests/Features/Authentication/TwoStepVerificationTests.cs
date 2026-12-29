using System.Net;
using System.Net.Http.Json;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.IntegrationTests.Common;
using BizConnect.IAM.IntegrationTests.Fixtures;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Features.Authentication;

[Trait("Flow", "Auth")]
public sealed class TwoStepVerificationTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task EnrolledStaff_NeedsTheAppCodeAtTheNextSignIn()
    {
        var staff = await SeedAccountAsync();
        await AssignAsync(staff, Guid.NewGuid(), custom: true);
        var (_, key) = await EnrollAsync(staff);
        Factory.Clock.Advance(TimeSpan.FromMinutes(1));

        var challenge = await ChallengeAsync(staff, "MFA_REQUIRED");
        using var wrong = await Client.PostAsJsonAsync("/api/auth/mfa/verify",
            new MfaChallengeRequest { ChallengeToken = challenge, Code = WrongCode(key) });
        Assert.False(wrong.IsSuccessStatusCode);
        using var right = await Client.PostAsJsonAsync("/api/auth/mfa/verify",
            new MfaChallengeRequest { ChallengeToken = challenge, Code = AppCode(key) });

        Assert.Equal(HttpStatusCode.OK, right.StatusCode);
        var session = (await right.Content.ReadFromJsonAsync<TokenPair>())!;
        using var profile = await SendAsync(session, HttpMethod.Get, "/api/accounts/me");
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
    }

    [Fact]
    public async Task ARecoveryCode_SignsInOnlyOnce()
    {
        var staff = await SeedAccountAsync();
        await AssignAsync(staff, Guid.NewGuid(), custom: true);
        var (enrolled, _) = await EnrollAsync(staff);
        Assert.Equal(10, enrolled.RecoveryCodes.Count);
        var code = enrolled.RecoveryCodes[0];

        using var first = await Client.PostAsJsonAsync("/api/auth/mfa/recovery",
            new MfaRecoveryRequest { ChallengeToken = await ChallengeAsync(staff, "MFA_REQUIRED"), RecoveryCode = code });
        using var second = await Client.PostAsJsonAsync("/api/auth/mfa/recovery",
            new MfaRecoveryRequest { ChallengeToken = await ChallengeAsync(staff, "MFA_REQUIRED"), RecoveryCode = code });

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.False(second.IsSuccessStatusCode);
    }

    private string WrongCode(string key) => AppCode(key) == "000000" ? "111111" : "000000";
}
