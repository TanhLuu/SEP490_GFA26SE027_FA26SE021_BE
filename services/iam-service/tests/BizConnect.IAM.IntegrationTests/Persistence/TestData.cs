using System.Net;
using System.Text.Json;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.IntegrationTests.Persistence;

internal static class TestData
{
    internal static readonly DateTimeOffset Now = new(2026, 9, 30, 0, 0, 0, TimeSpan.Zero);
    internal static byte[] Hash() => Guid.NewGuid().ToByteArray();
    internal static Account Account(string? email = null) => new()
    {
        AccountId = Guid.NewGuid(), Email = email ?? $"{Guid.NewGuid():N}@example.test",
        DisplayName = "Persistence test", Status = AccountStatus.ACTIVE,
        CreationSource = AccountCreationSource.SELF_REGISTRATION,
        CreatedAt = Now, UpdatedAt = Now, StatusChangedAt = Now
    };
    internal static Role Role() => new()
    {
        RoleId = Guid.NewGuid(), Code = Guid.NewGuid().ToString("N"), Name = "Test role",
        RoleType = RoleType.CUSTOM, OwnerScopeType = OwnerScopeType.TENANT,
        OwnerScopeId = Guid.NewGuid(), Status = RoleStatus.ACTIVE,
        CreatedAt = Now, UpdatedAt = Now
    };
    internal static Device Device(Guid accountId) => new()
    {
        DeviceId = Guid.NewGuid(), AccountId = accountId,
        DeviceIdentifierHash = Hash(), FirstSeenAt = Now, LastSeenAt = Now
    };
    internal static Session Session(Guid accountId) => new()
    {
        SessionId = Guid.NewGuid(), AccountId = accountId, IpAddress = IPAddress.Parse("2001:db8::42"),
        CreatedAt = Now, LastSeenAt = Now, IdleExpiresAt = Now.AddHours(1),
        AbsoluteExpiresAt = Now.AddDays(1)
    };
    internal static AccountActionToken ActionToken(Guid accountId) => new()
    {
        TokenId = Guid.NewGuid(), AccountId = accountId, Purpose = AccountActionTokenPurpose.EMAIL_VERIFICATION,
        TokenHash = Hash(), CreatedAt = Now, ExpiresAt = Now.AddHours(1)
    };
    internal static RefreshToken RefreshToken(Guid sessionId) => new()
    {
        RefreshTokenId = Guid.NewGuid(), SessionId = sessionId, TokenHash = Hash(),
        IssuedAt = Now, ExpiresAt = Now.AddDays(1)
    };
    internal static MfaFactor Factor(Guid accountId) => new()
    {
        FactorId = Guid.NewGuid(), AccountId = accountId, FactorType = MfaFactorType.TOTP,
        SecretCiphertext = Hash(), EncryptionKeyVersion = "test-key-version",
        Status = MfaFactorStatus.PENDING, CreatedAt = Now
    };
    internal static MfaRecoveryCode RecoveryCode(Guid factorId) => new()
    {
        RecoveryCodeId = Guid.NewGuid(), FactorId = factorId, CodeHash = Hash(), CreatedAt = Now
    };
    internal static AccountRoleAssignment Assignment(Guid accountId, Guid roleId) => new()
    {
        AssignmentId = Guid.NewGuid(), AccountId = accountId, RoleId = roleId,
        TargetScopeType = ScopeType.TENANT, TargetScopeId = Guid.NewGuid(),
        Status = RoleAssignmentStatus.ACTIVE, GrantSourceType = RoleGrantSourceType.MANUAL,
        EffectiveFrom = Now, CreatedAt = Now
    };
    internal static AccessInvitation Invitation(Guid accountId, Guid roleId) => new()
    {
        InvitationId = Guid.NewGuid(), InviterAccountId = accountId, InviteeEmail = "invitee@example.test",
        RoleId = roleId, TargetScopeType = AccessInvitationTargetScopeType.TENANT,
        TargetScopeId = Guid.NewGuid(), TokenHash = Hash(), Status = AccessInvitationStatus.PENDING,
        CreatedAt = Now, ExpiresAt = Now.AddDays(1)
    };
    internal static InboxMessage Inbox() => new()
    {
        EventId = Guid.NewGuid(), EventType = "TestEvent", ProducerService = "test-producer",
        PayloadVersion = 1, Payload = JsonDocument.Parse("{\"test\":true}"),
        OccurredAt = Now, ReceivedAt = Now, Status = InboxMessageStatus.PENDING
    };
    internal static OutboxMessage Outbox() => new()
    {
        EventId = Guid.NewGuid(), EventType = "TestEvent", PayloadVersion = 1,
        Payload = JsonDocument.Parse("{\"test\":true}"), OccurredAt = Now,
        Status = OutboxMessageStatus.PENDING
    };
}
