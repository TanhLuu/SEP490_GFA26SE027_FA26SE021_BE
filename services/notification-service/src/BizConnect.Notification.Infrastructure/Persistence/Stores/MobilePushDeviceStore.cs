using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.Push;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.Notification.Infrastructure.Push;

public sealed class PushTokenProtection(IDataProtectionProvider keys)
{
    private readonly IDataProtector protector = keys.CreateProtector("BizConnect.Notification.AndroidFcmToken.v1");
    public byte[] Protect(string token) => protector.Protect(Encoding.UTF8.GetBytes(token));
    public string Unprotect(byte[] ciphertext) => Encoding.UTF8.GetString(protector.Unprotect(ciphertext));
}

public sealed class PostgresMobilePushDeviceStore(NotificationDbContext db, PushTokenProtection protection, TimeProvider clock) : IMobilePushDeviceStore
{
    public async Task<PushDeviceRegistration> RegisterAsync(Guid account, RegisterPushDeviceRequest request, CancellationToken ct)
    {
        MobilePushRules.Validate(account, request);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(request.InstallationId));
        var now = clock.GetUtcNow();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var accountLock = SHA256.HashData(Encoding.UTF8.GetBytes("push-account:" + account.ToString("D")));
        foreach (var key in new[] {BinaryPrimitives.ReadInt64BigEndian(hash), BinaryPrimitives.ReadInt64BigEndian(accountLock)}.Distinct().Order())
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({key})", ct);
        var device = await db.DeviceTokens.FromSqlInterpolated($"SELECT * FROM public.device_token WHERE token_hash = {hash} FOR UPDATE")
            .SingleOrDefaultAsync(ct);
        if (device is null)
        {
            if (await db.DeviceTokens.CountAsync(x => x.AccountId == account && x.Status == DeviceTokenStatus.ACTIVE, ct) >= 20)
                throw new AdminFault(409, "PUSH_DEVICE_LIMIT_REACHED");
            device = new DeviceToken {DeviceTokenId = Guid.NewGuid(), CreatedAt = now, TokenHash = hash};
            db.DeviceTokens.Add(device);
        }
        // Possession of the current native token binds this installation to the signed-in account.
        device.AccountId = account; device.Platform = DevicePlatform.ANDROID;
        device.TokenCiphertext = protection.Protect(request.InstallationId); device.Status = DeviceTokenStatus.ACTIVE;
        device.LastSeenAt = now < device.CreatedAt ? device.CreatedAt : now;
        if (request.PreviousDeviceId is {} previous && previous != device.DeviceTokenId)
            await db.DeviceTokens.Where(x => x.DeviceTokenId == previous && x.AccountId == account)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, DeviceTokenStatus.REVOKED), ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(device.DeviceTokenId);
    }
    public async Task RevokeAsync(Guid account, Guid? device, CancellationToken ct)
    {
        if (account == Guid.Empty || device == Guid.Empty) throw new AdminFault(400, "INVALID_PUSH_DEVICE");
        await db.DeviceTokens.Where(x => x.AccountId == account && (device == null || x.DeviceTokenId == device))
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, DeviceTokenStatus.REVOKED), ct);
    }
}
