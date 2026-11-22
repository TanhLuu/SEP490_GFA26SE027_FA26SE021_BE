using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence;

/// <summary>Migrations of the public schema only. Every Community table belongs to an association and is created in the
/// association's schema (<see cref="CommunityEventDbContext"/> migrations); public keeps just the schema registry, which
/// is read outside EF, so this model has no entities.</summary>
public sealed class CommunityPublicDbContext(DbContextOptions<CommunityPublicDbContext> options) : DbContext(options);
