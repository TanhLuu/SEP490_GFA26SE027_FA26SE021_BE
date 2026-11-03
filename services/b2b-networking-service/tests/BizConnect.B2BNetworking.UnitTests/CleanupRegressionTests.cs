using BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetConnections;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Behaviors;
using BizConnect.B2BNetworking.Application.Features.BusinessCards;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class CleanupRegressionTests
{
    [Fact, Trait("Category", "CleanupRegression")]
    public async Task Qr_resolution_uses_one_authoritative_package_check()
    {
        var company = Guid.NewGuid(); var calls = 0;
        var (access, setup) = Stub<IB2BPackageAccess>.Create();
        setup.On(nameof(IB2BPackageAccess.RequireCompanyAsync), args =>
        {
            Assert.Equal(company, args[0]); calls++; return Task.CompletedTask;
        });
        await new BusinessCardResolver(new CardProfiles(), access).ResolveAsync(CompanyCardQr.For(company), default);
        Assert.Equal(1, calls);
    }

    [Fact, Trait("Category", "CleanupRegression")]
    public async Task Qr_keeps_the_not_found_response_for_an_inactive_company()
    {
        var (access, setup) = Stub<IB2BPackageAccess>.Create();
        setup.On(nameof(IB2BPackageAccess.RequireCompanyAsync), _ => Task.FromException(new RequestFailure(403, "ACTIVE_COMPANY_REQUIRED")));
        var error = await Assert.ThrowsAsync<RequestFailure>(() =>
            new BusinessCardResolver(new CardProfiles(), access).ResolveAsync(CompanyCardQr.For(Guid.NewGuid()), default));
        Assert.Equal(404, error.Status);
        Assert.Equal("BUSINESS_CARD_QR_NOT_FOUND", error.Code);
    }

    private sealed class AuthoritySpy : ICompanyAuthority
    {
        public List<Guid> Refreshed { get; } = [];
        public Task<bool> RefreshAsync(Guid company, CancellationToken ct) { Refreshed.Add(company); return Task.FromResult(true); }
        public Task RefreshDirectoryAsync(CancellationToken ct) => Task.CompletedTask;
    }

    [Fact, Trait("Category", "CleanupRegression")]
    public async Task Context_validation_does_not_repeat_the_package_boundary_sender_refresh()
    {
        var company = Guid.NewGuid(); var authority = new AuthoritySpy(); var handled = false;
        var behavior = new CompanyAuthorityBehavior<GetConnectionsQuery, int>(TestActor.Owner(company), authority);
        await behavior.Handle(new(company), _ => { handled = true; return Task.FromResult(1); }, default);
        Assert.True(handled);
        Assert.Empty(authority.Refreshed);
    }

    [Fact, Trait("Category", "CleanupRegression")]
    public async Task Requested_company_mismatch_still_blocks_the_handler()
    {
        var authority = new AuthoritySpy(); var handled = false;
        var behavior = new CompanyAuthorityBehavior<GetConnectionsQuery, int>(TestActor.Owner(Guid.NewGuid()), authority);
        var error = await Assert.ThrowsAsync<RequestFailure>(() => behavior.Handle(new(Guid.NewGuid()),
            _ => { handled = true; return Task.FromResult(1); }, default));
        Assert.Equal("COMPANY_CONTEXT_MISMATCH", error.Code);
        Assert.False(handled);
    }

    [Theory, Trait("Category", "CleanupRegression")]
    [InlineData(PostgresErrorCodes.UniqueViolation, true)]
    [InlineData(PostgresErrorCodes.ForeignKeyViolation, true)]
    [InlineData(PostgresErrorCodes.CheckViolation, false)]
    [InlineData(PostgresErrorCodes.NotNullViolation, false)]
    [InlineData(PostgresErrorCodes.UndefinedColumn, false)]
    public void Recommendation_retry_only_accepts_known_write_races(string code, bool expected)
    {
        var error = new DbUpdateException("fixture", new PostgresException("fixture", "ERROR", "ERROR", code));
        Assert.Equal(expected, PostgresFailure.IsRecommendationRace(error));
    }

    [Fact, Trait("Category", "CleanupRegression")]
    public void Unexpected_storage_failures_are_not_a_lost_recommendation_race()
    {
        Assert.False(PostgresFailure.IsRecommendationRace(new DbUpdateException("fixture", new IOException("fixture"))));
        Assert.True(PostgresFailure.IsRecommendationRace(new DbUpdateConcurrencyException("fixture")));
    }
}
