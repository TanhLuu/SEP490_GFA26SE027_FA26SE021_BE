using System.Text.Json;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using BizConnect.B2BNetworking.Domain;
using BizConnect.Caching;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class MeasurementUnitCacheTests
{
    private sealed class Actor(string? role, Guid? account) : ICurrentActor
    {
        public Guid? AccountId => account;
        public string? Role => role;
        public string? ScopeType => "PLATFORM";
        public Guid? TenantId => null;
        public Guid? CompanyId => null;
        public IReadOnlySet<string> Permissions => new HashSet<string>();
    }
    private sealed class Clock : IClock { public DateTimeOffset UtcNow => DateTimeOffset.UtcNow; }
    private sealed class Repository : IMeasurementUnitRepository
    {
        public Task<PagedResult<MeasurementUnit>> ListAsync(string? search, bool? active, int page, int size, CancellationToken ct) =>
            Task.FromResult(new PagedResult<MeasurementUnit>([MeasurementUnit.Create("Thùng", true, DateTimeOffset.UtcNow)], page, size, 1));
        public Task<MeasurementUnit> SaveAsync(Guid? id, MeasurementUnitInput input, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task DeleteAsync(Guid id, long version, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class RoundtripCache : IReadCache
    {
        public int Calls;
        public async Task<T> ReadAsync<T>(string scope, string feature, object identity, int seconds, Func<CancellationToken, Task<T>> source, CancellationToken ct)
        {
            Calls++;
            return JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(await source(ct)))!;
        }
    }
    [Fact]
    public async Task Cache_roundtrip_preserves_read_DTO_without_modifying_domain_private_setters()
    {
        var cache = new RoundtripCache();
        var catalog = new MeasurementUnitCatalog(new Repository(), new Actor("SUPER_ADMIN", Guid.NewGuid()), new Clock(), cache);
        var result = await catalog.ListAsync(null, null, 1, 20, true, default);
        var unit = Assert.Single(result.Items);
        Assert.NotEqual(Guid.Empty, unit.MeasurementUnitId); Assert.Equal("Thùng", unit.Name);
        Assert.StartsWith("DVT-", unit.Code); Assert.True(unit.IsActive); Assert.NotEqual(default, unit.CreatedAt);
    }
    [Fact]
    public async Task Live_authorization_runs_even_when_cache_can_return_a_value()
    {
        var cache = new RoundtripCache();
        var catalog = new MeasurementUnitCatalog(new Repository(), new Actor("BUSINESS_OWNER", Guid.NewGuid()), new Clock(), cache);
        await Assert.ThrowsAsync<RequestFailure>(() => catalog.ListAsync(null, null, 1, 20, true, default));
        Assert.Equal(0, cache.Calls);
    }
}
