using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.Testing.Integration;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.IntegrationTests;

/// <summary>Disposable community database after all migrations.</summary>
public sealed class CommunityDatabase : IsolatedDatabase<CommunityEventDbContext>
{
    public override CommunityEventDbContext Open() => new(new DbContextOptionsBuilder<CommunityEventDbContext>().UseNpgsql(ConnectionString).Options);
}
