using System.Reflection;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

/// <summary>Platform-wide tables stay in public; association schemas only get association tables.</summary>
public sealed class AssociationSchemaModelTests
{
    private const string Design = "Host=localhost;Database=design;Username=design;Password=design";

    private static CompanyMembershipAssociationDbContext Association() =>
        new(new DbContextOptionsBuilder<CompanyMembershipAssociationDbContext>().UseNpgsql(Design).Options);

    private static CompanyMembershipDbContext Runtime() =>
        new(new DbContextOptionsBuilder<CompanyMembershipDbContext>().UseNpgsql(Design).Options);

    private static HashSet<string> SharedTables()
    {
        using var db = Runtime();
        return CompanyMembershipDbContext.SharedEntities.Select(t => db.Model.FindEntityType(t)!.GetTableName()!).ToHashSet();
    }

    [Fact]
    public void Association_migrations_match_the_model()
    {
        // A change to an association table needs a migration in both contexts (public and association schemas).
        using var db = Association();
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public void Platform_tables_are_schema_qualified_and_association_tables_follow_the_session_schema()
    {
        using var db = Runtime();
        foreach (var entity in db.Model.GetEntityTypes())
        {
            var shared = CompanyMembershipDbContext.SharedEntities.Contains(entity.ClrType);
            Assert.Equal(shared ? "public" : null, entity.GetSchema());
        }
    }

    [Fact]
    public void Association_migrations_never_touch_platform_tables()
    {
        var shared = SharedTables();
        using var db = Association();
        var assembly = db.GetService<IMigrationsAssembly>();
        Assert.NotEmpty(assembly.Migrations);
        foreach (var (id, type) in assembly.Migrations)
        {
            var migration = (Migration)Activator.CreateInstance(type.AsType())!;
            foreach (var operation in migration.UpOperations.Concat(migration.DownOperations))
            {
                var table = operation switch
                {
                    TableOperation t => t.Name,
                    CreateIndexOperation i => i.Table,
                    ColumnOperation c => c.Table,
                    AddForeignKeyOperation f => f.Table,
                    InsertDataOperation d => d.Table,
                    UpdateDataOperation d => d.Table,
                    DeleteDataOperation d => d.Table,
                    DropTableOperation d => d.Name,
                    _ => operation.GetType().GetProperty("Table", BindingFlags.Public | BindingFlags.Instance)?.GetValue(operation) as string
                };
                Assert.False(table is not null && shared.Contains(table), $"{id} touches the platform table {table}.");
            }
        }
    }
}
