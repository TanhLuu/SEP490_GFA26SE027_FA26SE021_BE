using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authorization.Commands.PlatformTenantAccess;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.IntegrationTests.Common;
using BizConnect.IAM.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Features.Authorization;

public sealed class AuthorizationQueryTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    private async Task<(Session Session, Device Device)> SessionAsync(Account account)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAMDbContext>();
        var now = Factory.Clock.GetUtcNow();
        var device = new Device { DeviceId = Guid.NewGuid(), AccountId = account.AccountId, DeviceIdentifierHash = Guid.NewGuid().ToByteArray(),
            FirstSeenAt = now, LastSeenAt = now };
        var session = new Session { SessionId = Guid.NewGuid(), AccountId = account.AccountId, DeviceId = device.DeviceId, CreatedAt = now,
            LastSeenAt = now, IdleExpiresAt = now.AddHours(1), AbsoluteExpiresAt = now.AddDays(1) };
        db.Devices.Add(device);
        db.Sessions.Add(session);
        await db.SaveChangesAsync();
        return (session, device);
    }

    private async Task<AuthorizationSubject> SubjectAsync(Guid accountId, Guid sessionId)
    {
        using var scope = Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IAuthorizationStore>().SubjectAsync(accountId, sessionId, default);
    }

    private async Task ChangeAsync(Func<IAMDbContext, Task> change)
    {
        using var scope = Factory.Services.CreateScope();
        await change(scope.ServiceProvider.GetRequiredService<IAMDbContext>());
    }

    [Fact]
    public async Task Subject_IsActiveOnlyForAVerifiedActiveAccountOnADeviceThatIsNotRevoked()
    {
        var account = await SeedAccountAsync();
        var (session, device) = await SessionAsync(account);

        var subject = await SubjectAsync(account.AccountId, session.SessionId);
        Assert.True(subject.Active);
        Assert.Equal(session.SessionId, subject.Session!.SessionId);

        var unknown = await SubjectAsync(account.AccountId, Guid.NewGuid());
        Assert.True(unknown.Active);
        Assert.Null(unknown.Session);

        var other = await SeedAccountAsync();
        Assert.Null((await SubjectAsync(other.AccountId, session.SessionId)).Session);
        Assert.Equal(new AuthorizationSubject(false, null), await SubjectAsync(Guid.NewGuid(), session.SessionId));

        await ChangeAsync(db => db.Devices.Where(d => d.DeviceId == device.DeviceId)
            .ExecuteUpdateAsync(x => x.SetProperty(d => d.RevokedAt, Factory.Clock.GetUtcNow())));
        var revoked = await SubjectAsync(account.AccountId, session.SessionId);
        Assert.False(revoked.Active);
        Assert.Equal(session.SessionId, revoked.Session!.SessionId);

        var unverified = await SeedAccountAsync(verified: false);
        var (unverifiedSession, _) = await SessionAsync(unverified);
        Assert.False((await SubjectAsync(unverified.AccountId, unverifiedSession.SessionId)).Active);
    }
}
