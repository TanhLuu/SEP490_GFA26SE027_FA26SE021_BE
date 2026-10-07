using System.Security.Claims;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Integration;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class FoundationTests
{
    [Fact]
    public void PayloadSerializationUsesAnExplicitJsonDocument()
    {
        using var document = System.Text.Json.JsonDocument.Parse("""{ "value": 1, "active": true }""");
        Assert.Equal("""{"value":1,"active":true}""",
            Application.Integration.IntegrationPayload.Serialize(document.RootElement));
    }

    [Fact]
    public void OptionalContextClaimsAreParsedOnlyWhenValid()
    {
        var company = Guid.NewGuid();
        var actor = new ClaimsCurrentActor(new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim("company_id", company.ToString()), new Claim("tenant_id", "invalid"),
            new Claim("unit_id", "00000000-0000-0000-0000-000000000000"),
            new Claim("permission", CommunityPermissions.EVENT_READ)
        }, "test")));
        Assert.Equal(company, actor.CompanyId);
        Assert.Null(actor.TenantId);
        Assert.Null(actor.UnitId);
        Assert.Contains(CommunityPermissions.EVENT_READ, actor.Permissions);
    }

    private static readonly Guid Tenant = Guid.NewGuid();
    private static readonly Guid Unit = Guid.NewGuid();
    private static ClaimsCurrentActor Actor(string role, Guid tenant, bool permission = false,
        string? scope = null, Guid? unit = null)
    {
        var claims = new List<Claim> { new("sub", Guid.NewGuid().ToString()), new("role", role), new("tenant_id", tenant.ToString()) };
        if (permission) claims.Add(new("permission", CommunityPermissions.CONTENT_MANAGE));
        if (scope is not null) claims.Add(new("scope_type", scope));
        if (unit is not null) claims.Add(new("unit_id", unit.ToString()!));
        return new(new ClaimsPrincipal(new ClaimsIdentity(claims, "test")));
    }

    [Fact]
    public void ValidAccountIdIsParsed()
    {
        var id = Guid.NewGuid();
        var actor = new ClaimsCurrentActor(new ClaimsPrincipal(new ClaimsIdentity([new("sub", id.ToString())], "test")));
        Assert.Equal(id, actor.AccountId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("bad")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void InvalidAccountIsAbsent(string? value)
    {
        var actor = new ClaimsCurrentActor(new ClaimsPrincipal(new ClaimsIdentity(
            value is null ? [] : new[] { new Claim("sub", value) }, "test")));
        Assert.Null(actor.AccountId);
    }

    [Fact]
    public void UnauthenticatedOrAmbiguousClaimsAreNotTrusted()
    {
        var claims = new[] { new Claim("sub", Guid.NewGuid().ToString()) };
        Assert.Null(new ClaimsCurrentActor(new ClaimsPrincipal(new ClaimsIdentity(claims))).AccountId);
        Assert.Null(new ClaimsCurrentActor(new ClaimsPrincipal(new ClaimsIdentity(claims.Concat(claims), "test"))).AccountId);
    }

    [Theory]
    [InlineData("ASSOCIATION_ADMIN", true, false, null, true)]
    [InlineData("ASSOCIATION_ADMIN", false, false, null, false)]
    [InlineData("CUSTOM", true, false, "TENANT", false)]
    [InlineData("CUSTOM", true, true, "TENANT", true)]
    [InlineData("CUSTOM", false, true, "TENANT", false)]
    [InlineData("CUSTOM", true, true, null, false)]
    [InlineData("BUSINESS_OWNER", true, true, "TENANT", false)]
    [InlineData("SUPER_ADMIN", true, true, "TENANT", false)]
    public void TenantPermissionIsDenyByDefault(string role, bool sameTenant, bool permission, string? scope, bool allowed)
    {
        var authorizer = new CommunityAccessAuthorizer(Actor(role, sameTenant ? Tenant : Guid.NewGuid(), permission, scope));
        var error = Record.Exception(() => authorizer.EnsureTenantPermission(Tenant, CommunityPermissions.CONTENT_MANAGE));
        if (allowed) Assert.Null(error); else Assert.IsType<ForbiddenException>(error);
    }

    [Fact]
    public void UnitStaffRequiresMatchingResourceUnit()
    {
        var authorizer = new CommunityAccessAuthorizer(Actor("CUSTOM", Tenant, true, "UNIT", Unit));
        authorizer.EnsureTenantPermission(Tenant, CommunityPermissions.CONTENT_MANAGE, Unit);
        Assert.Throws<ForbiddenException>(() => authorizer.EnsureTenantPermission(Tenant, CommunityPermissions.CONTENT_MANAGE));
        Assert.Throws<ForbiddenException>(() => authorizer.EnsureTenantPermission(Tenant, CommunityPermissions.CONTENT_MANAGE, Guid.NewGuid()));
    }

    [Fact]
    public void MissingIdentityAndUnknownPermissionAreDenied()
    {
        Assert.Throws<UnauthenticatedException>(() => new CommunityAccessAuthorizer(
            new ClaimsCurrentActor(new ClaimsPrincipal())).EnsureTenantPermission(Tenant, CommunityPermissions.CONTENT_READ));
        Assert.Throws<ForbiddenException>(() => new CommunityAccessAuthorizer(Actor("ASSOCIATION_ADMIN", Tenant))
            .EnsureTenantPermission(Tenant, "UNKNOWN"));
    }

    private static MessageData Data() => new(Guid.NewGuid(), "example.changed.v1", 1, """{"value":1}""",
        new DateTimeOffset(2026, 10, 5, 12, 0, 0, TimeSpan.FromHours(7)));

    [Fact]
    public void InboxLifecyclePreservesUtcAndTerminalState()
    {
        var data = Data();
        var message = InboxMessage.Receive(data, "example-service", data.OccurredAt);
        Assert.Equal("PENDING", message.Status);
        Assert.Equal(TimeSpan.Zero, message.OccurredAt.Offset);
        Assert.Equal(TimeSpan.Zero, message.ReceivedAt.Offset);
        message.MarkFailed("TEMPORARY_FAILURE");
        Assert.Equal("FAILED", message.Status);
        Assert.Equal(1, message.RetryCount);
        message.MarkProcessed(data.OccurredAt.AddMinutes(1));
        Assert.Equal("PROCESSED", message.Status);
        Assert.Null(message.LastError);
        Assert.Equal(TimeSpan.Zero, message.ProcessedAt!.Value.Offset);
        Assert.Throws<InvalidOperationException>(() => message.MarkFailed("FAILURE"));
    }

    [Fact]
    public void OutboxLifecyclePersistsPublicationTime()
    {
        var data = Data();
        var message = OutboxMessage.CreatePending(data);
        Assert.Null(message.PublishedAt);
        Assert.Equal("PENDING", message.Status);
        message.MarkFailed("TRANSPORT_UNAVAILABLE");
        message.MarkFailed("TRANSPORT_UNAVAILABLE");
        Assert.Equal(2, message.RetryCount);
        Assert.Equal("FAILED", message.Status);
        message.MarkPublished(data.OccurredAt.AddMinutes(1));
        var publishedAt = message.PublishedAt;
        message.MarkPublished(data.OccurredAt.AddMinutes(2));
        Assert.Equal(publishedAt, message.PublishedAt);
        Assert.Equal("PUBLISHED", message.Status);
        Assert.Equal(TimeSpan.Zero, message.PublishedAt!.Value.Offset);
        Assert.Null(message.LastError);
        Assert.Throws<InvalidOperationException>(() => message.MarkFailed("FAILURE"));
    }

    [Fact]
    public void InvalidEnvelopeAndTimeAreRejected()
    {
        Assert.Throws<ArgumentException>(() => OutboxMessage.CreatePending(Data() with { PayloadVersion = 0 }));
        Assert.Throws<ArgumentException>(() => OutboxMessage.CreatePending(Data() with { Payload = "[]" }));
        var data = Data();
        Assert.Throws<ArgumentException>(() => OutboxMessage.CreatePending(data).MarkPublished(data.OccurredAt.AddMinutes(-1)));
    }

    [Fact]
    public void PaginationIsBounded()
    {
        Assert.Equal(20, new PageRequest().PageSize);
        Assert.Equal(40, new PageRequest(3).Offset);
        Assert.Throws<ArgumentException>(() => new PageRequest(0));
        Assert.Throws<ArgumentException>(() => new PageRequest(1, 101));
        Assert.Throws<ArgumentException>(() => new PageRequest(int.MaxValue));
    }
}
