using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessCards;
using BizConnect.B2BNetworking.Application.Meetings;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Infrastructure.Integration;
using Microsoft.AspNetCore.DataProtection;
using Xunit;
namespace BizConnect.B2BNetworking.UnitTests;

public sealed class PersonalBusinessCardTests
{
    [Fact]
    public async Task Reopening_reuses_card_and_reads_current_profile_without_new_issuance()
    {
        var f = new Fixture();
        var first = await f.Handler.Handle(new(f.Company), default);
        f.Profile.Name = "Người đại diện mới";
        var next = await f.Handler.Handle(new(f.Company), default);
        Assert.Equal(first.Card.BusinessCardId, next.Card.BusinessCardId);
        Assert.Equal("Người đại diện mới", next.Card.DisplayName);
        Assert.Equal("Công ty đã duyệt", next.CompanyDisplayName);
        Assert.Null(next.Card.PositionTitle);
        Assert.Equal(1, f.Repository.AddCalls);
        Assert.Single(f.Events.Messages);
        Assert.Equal(first.Card.BusinessCardId, (await f.Resolver.ResolveAsync(first.QrToken!, default)).BusinessCardId);
    }
    [Fact]
    public async Task Rotation_invalidates_all_previous_tokens_but_not_the_card_identity()
    {
        var f = new Fixture();
        var old = await f.Handler.Handle(new(f.Company), default);
        var another = await f.Handler.Handle(new(f.Company), default);
        var rotated = await f.Handler.Handle(new(f.Company, true), default);
        Assert.Equal(old.Card.BusinessCardId, rotated.Card.BusinessCardId);
        foreach (var token in new[] { old.QrToken!, another.QrToken! })
            Assert.Equal("BUSINESS_CARD_QR_NOT_FOUND", (await Assert.ThrowsAsync<RequestFailure>(() => f.Resolver.ResolveAsync(token, default))).Code);
        Assert.Equal(rotated.Card.BusinessCardId, (await f.Resolver.ResolveAsync(rotated.QrToken!, default)).BusinessCardId);
        Assert.Equal(1, f.Repository.AddCalls);
    }
    [Fact]
    public async Task Revocation_tampering_and_inactive_company_fail_closed()
    {
        var f = new Fixture(); var card = await f.Handler.Handle(new(f.Company), default);
        Assert.Null(f.Tokens.Read("bc1.not-a-protected-code"));
        Assert.Null(f.Tokens.Read(card.QrToken! + "x"));
        Assert.Null(f.Tokens.Read(new string('x', 2049)));
        f.Repository.Card!.Revoke();
        Assert.Null((await f.Handler.Handle(new(f.Company), default)).QrToken);
        await Assert.ThrowsAsync<RequestFailure>(() => f.Resolver.ResolveAsync(card.QrToken!, default));
        await f.Handler.Handle(new(f.Company, true), default);
        f.Repository.Company.Status = "SUSPENDED";
        Assert.Equal("ACTIVE_COMPANY_REQUIRED", (await Assert.ThrowsAsync<RequestFailure>(() => f.Handler.Handle(new(f.Company), default))).Code);
    }
    [Fact]
    public async Task Caller_cannot_issue_for_another_company_or_without_verified_representation()
    {
        var f = new Fixture();
        await Assert.ThrowsAsync<RequestFailure>(() => f.Handler.Handle(new(Guid.NewGuid()), default));
        f.Verifier.Allowed = false;
        await Assert.ThrowsAsync<RequestFailure>(() => f.Handler.Handle(new(f.Company), default));
        Assert.Equal(0, f.Repository.AddCalls);
        Assert.NotEqual(EnsurePersonalBusinessCardHandler.CardId(f.Company, f.Account), EnsurePersonalBusinessCardHandler.CardId(f.Company, Guid.NewGuid()));
    }
    private sealed class Fixture
    {
        public Guid Company { get; } = Guid.NewGuid(); public Guid Account { get; } = Guid.NewGuid();
        public Repository Repository { get; } = new(); public Profile Profile { get; } = new();
        public Verifier Verifier { get; } = new(); public Events Events { get; } = new();
        public BusinessCardShareTokens Tokens { get; } = new(new EphemeralDataProtectionProvider());
        public EnsurePersonalBusinessCardHandler Handler { get; }
        public BusinessCardResolver Resolver { get; }
        public Fixture()
        {
            Repository.Company = new() { CompanyId = Company, DisplayName = "Công ty đã duyệt", Status = "ACTIVE" };
            Handler = new(Repository, new Uow(), Profile, Tokens, Verifier, new Actor(Company, Account), new Clock(), Events);
            Resolver = new(Repository, new Clock(), new Authority(Repository), new Package(), Tokens);
        }
    }
    private sealed class Clock : IClock { public DateTimeOffset UtcNow => DateTimeOffset.UtcNow; }
    private sealed class Actor(Guid company, Guid account) : ICurrentActor
    {
        public Guid? AccountId => account; public Guid? CompanyId => company; public string? Role => "BUSINESS_OWNER";
        public string? ScopeType => "COMPANY"; public Guid? TenantId => null; public IReadOnlySet<string> Permissions { get; } = new HashSet<string>();
    }
    private sealed class Profile : IBusinessCardOwnerProfile { public string Name = "Chủ doanh nghiệp"; public Task<string> NameAsync(Guid id, CancellationToken ct) => Task.FromResult(Name); }
    private sealed class Verifier : IMeetingParticipantVerifier { public bool Allowed = true; public Task<bool> RepresentsAsync(Guid a, Guid c, CancellationToken ct) => Task.FromResult(Allowed); }
    private sealed class Uow : IBusinessCardUnitOfWork { public Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> op, CancellationToken ct) => op(ct); }
    private sealed class Repository : IBusinessCardRepository
    {
        public BusinessCard? Card; public CompanySearchProjection Company = null!; public int AddCalls;
        public Task<CompanySearchProjection?> CompanyAsync(Guid id, CancellationToken ct) => Task.FromResult<CompanySearchProjection?>(Company.CompanyId == id ? Company : null);
        public Task<BusinessCard?> OwnAsync(Guid c, Guid a, Guid id, CancellationToken ct) => Task.FromResult(Card?.CompanyId == c && Card.OwnerAccountId == a && Card.BusinessCardId == id ? Card : null);
        public Task<BusinessCard?> ByIdAsync(Guid id, CancellationToken ct) => Task.FromResult(Card?.BusinessCardId == id ? Card : null);
        public Task<BusinessCard?> ByHashAsync(byte[] hash, CancellationToken ct) => Task.FromResult(Card?.QrTokenHash.SequenceEqual(hash) == true ? Card : null);
        public void Add(BusinessCard card) { AddCalls++; Card = card; }
        public Task<PagedResult<BusinessCardView>> OwnListAsync(Guid c, Guid a, int p, int s, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class Events : IOutboxRepository
    {
        public List<OutboxMessage> Messages { get; } = [];
        public Task AddAsync(OutboxMessage m, CancellationToken ct) { Messages.Add(m); return Task.CompletedTask; }
        public Task<IReadOnlyList<OutboxMessage>> GetPendingAsync(int n, CancellationToken ct) => Task.FromResult<IReadOnlyList<OutboxMessage>>(Messages);
        public Task MarkPublishedAsync(Guid id, CancellationToken ct) => Task.CompletedTask;
        public Task MarkFailedAsync(Guid id, CancellationToken ct) => Task.CompletedTask;
    }
    private sealed class Authority(Repository repo) : ICompanyAuthority
    {
        public Task<bool> RefreshAsync(Guid id, CancellationToken ct) => Task.FromResult(repo.Company.CompanyId == id && repo.Company.Status == "ACTIVE");
        public Task RefreshDirectoryAsync(CancellationToken ct) => Task.CompletedTask;
    }
    private sealed class Package : IB2BPackageAccess
    {
        public Task RequireAsync(object r, CancellationToken ct) => Task.CompletedTask;
        public Task RequireCompanyAsync(Guid c, CancellationToken ct) => Task.CompletedTask;
        public Task RequireConversationAsync(Guid c, Guid v, CancellationToken ct) => Task.CompletedTask;
        public Task<bool> IsTenantEnabledAsync(Guid t, CancellationToken ct) => Task.FromResult(true);
    }
}
