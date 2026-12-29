using System.Net;
using System.Net.Http.Json;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.IntegrationTests.Common;
using BizConnect.IAM.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Features.Authentication;

/// <summary>Registration, password recovery, password change and sessions of one account, through the public API.</summary>
[Trait("Flow", "Auth")]
public sealed class AccountAccessTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    private const string NewPassword = "ChangedPass2@";

    [Fact]
    public async Task RegisteredBusiness_SignsInOnlyAfterEnteringTheEmailedCode()
    {
        const string email = "owner@integration.test";
        using var registered = await Client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest { Email = email, Password = Password, DisplayName = "Nguyễn Văn Chủ" });
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        var account = new Account { AccountId = Guid.Empty, Email = email, DisplayName = "" };
        using var early = await LoginAsync(account);
        await AssertErrorAsync(early, HttpStatusCode.Forbidden, "EMAIL_VERIFICATION_REQUIRED");

        using var verified = await Client.PostAsJsonAsync("/api/auth/verify-email",
            new VerifyEmailRequest { Email = email, Code = Code(email, AccountActionTokenPurpose.EMAIL_VERIFICATION) });
        Assert.Equal(HttpStatusCode.NoContent, verified.StatusCode);

        using var login = await LoginAsync(account);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var scope = Factory.Services.CreateScope();
        var saved = await scope.ServiceProvider.GetRequiredService<IAMDbContext>().Accounts.AsNoTracking().SingleAsync();
        Assert.Equal((AccountStatus.ACTIVE, true), (saved.Status, saved.EmailVerifiedAt is not null));
    }

    [Fact]
    public async Task FiveWrongVerificationCodes_StopTheRightCodeFromWorking()
    {
        const string email = "locked@integration.test";
        using var registered = await Client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest { Email = email, Password = Password, DisplayName = "Trần Thị Khóa" });
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        var right = Code(email, AccountActionTokenPurpose.EMAIL_VERIFICATION);
        var wrong = right == "000000" ? "111111" : "000000";
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            using var denied = await Client.PostAsJsonAsync("/api/auth/verify-email", new VerifyEmailRequest { Email = email, Code = wrong });
            Assert.False(denied.IsSuccessStatusCode);
        }

        using var late = await Client.PostAsJsonAsync("/api/auth/verify-email", new VerifyEmailRequest { Email = email, Code = right });

        Assert.False(late.IsSuccessStatusCode);
        using var scope = Factory.Services.CreateScope();
        Assert.Equal(AccountStatus.PENDING_VERIFICATION,
            (await scope.ServiceProvider.GetRequiredService<IAMDbContext>().Accounts.AsNoTracking().SingleAsync()).Status);
    }

    [Fact]
    public async Task ForgottenPassword_IsReplacedWithTheEmailedCode_AndEndsOldSessions()
    {
        var account = await SeedAccountAsync();
        var session = await SignInAsync(account);
        using var asked = await Client.PostAsJsonAsync("/api/auth/forgot-password", new EmailRequest { Email = account.Email });
        Assert.Equal(HttpStatusCode.Accepted, asked.StatusCode);

        using var reset = await Client.PostAsJsonAsync("/api/auth/reset-password", new ResetPasswordRequest
        { Email = account.Email, Code = Code(account.Email, AccountActionTokenPurpose.PASSWORD_RESET), NewPassword = NewPassword });
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);

        using var oldSession = await SendAsync(session, HttpMethod.Get, "/api/accounts/me");
        Assert.Equal(HttpStatusCode.Unauthorized, oldSession.StatusCode);
        using var oldPassword = await LoginAsync(account);
        Assert.Equal(HttpStatusCode.Unauthorized, oldPassword.StatusCode);
        using var newPassword = await LoginAsync(account, NewPassword);
        Assert.Equal(HttpStatusCode.OK, newPassword.StatusCode);
    }

    [Fact]
    public async Task ChangedPassword_EndsEverySession_AndTheOldPasswordStopsWorking()
    {
        var account = await SeedAccountAsync();
        var phone = await SignInAsync(account);
        var web = await SignInAsync(account);

        using var same = await SendAsync(web, HttpMethod.Post, "/api/accounts/me/change-password",
            new ChangePasswordRequest { CurrentPassword = Password, NewPassword = Password });
        await AssertErrorAsync(same, HttpStatusCode.BadRequest, "PASSWORD_UNCHANGED");
        using var changed = await SendAsync(web, HttpMethod.Post, "/api/accounts/me/change-password",
            new ChangePasswordRequest { CurrentPassword = Password, NewPassword = NewPassword });
        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);

        foreach (var session in new[] { phone, web })
        {
            using var ended = await SendAsync(session, HttpMethod.Get, "/api/accounts/me");
            Assert.Equal(HttpStatusCode.Unauthorized, ended.StatusCode);
        }
        using var oldPassword = await LoginAsync(account);
        Assert.Equal(HttpStatusCode.Unauthorized, oldPassword.StatusCode);
    }

    [Fact]
    public async Task EndingAnotherSession_KeepsTheCurrentOne()
    {
        var account = await SeedAccountAsync();
        var other = await SignInAsync(account);
        var current = await SignInAsync(account);

        using var ended = await SendAsync(current, HttpMethod.Delete, $"/api/accounts/me/sessions/{other.SessionId}");
        Assert.Equal(HttpStatusCode.NoContent, ended.StatusCode);

        using var otherDevice = await SendAsync(other, HttpMethod.Get, "/api/accounts/me");
        using var thisDevice = await SendAsync(current, HttpMethod.Get, "/api/accounts/me");
        Assert.Equal((HttpStatusCode.Unauthorized, HttpStatusCode.OK), (otherDevice.StatusCode, thisDevice.StatusCode));
    }

    private string Code(string email, AccountActionTokenPurpose purpose) => Factory.Messages.Codes[(email, purpose)];
}
