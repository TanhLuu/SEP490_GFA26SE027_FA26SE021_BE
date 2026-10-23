using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class MembershipAllowanceSchemaTests
{
    [Fact]
    public void New_association_baseline_has_four_limits_and_one_ledger_without_shared_catalogue_writes()
    {
        using var db = new CompanyMembershipAssociationDbContext(new DbContextOptionsBuilder<CompanyMembershipAssociationDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=design_only;Username=design_only").Options);
        using var main = new CompanyMembershipDbContext(new DbContextOptionsBuilder<CompanyMembershipDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=design_only;Username=design_only").Options);
        Assert.False(main.Database.HasPendingModelChanges());
        var operations = MembershipAssociationBaseline.Operations(db);
        var tables = operations.OfType<CreateTableOperation>().ToArray();
        Assert.DoesNotContain(tables, t => t.Schema == "public" || t.Name.Contains("Benefit"));
        var version = Assert.Single(tables, t => t.Name == "MembershipPackageVersion");
        foreach (var column in new[] { "ai_questions_per_month", "connection_requests_per_month", "meeting_requests_per_month", "max_open_business_needs" })
            Assert.Contains(version.Columns, c => c.Name == column && c.IsNullable && c.ClrType == typeof(long));
        var ledger = Assert.Single(tables, t => t.Name == "MembershipAllowanceUsage");
        Assert.DoesNotContain(ledger.Columns, c => c.Name == "remaining_snapshot");
        Assert.Contains(operations.OfType<CreateIndexOperation>(), i => i.Table == ledger.Name && i.IsUnique && i.Columns.SequenceEqual(new[] { "idempotency_key" }));
        Assert.DoesNotContain(operations, o => o is InsertDataOperation { Schema: "public" });
        var sql = string.Join('\n', db.GetService<IMigrationsSqlGenerator>().Generate(operations, db.GetService<IDesignTimeModel>().Model).Select(c => c.CommandText));
        Assert.Contains("REFERENCES public.\"Company\"", sql);
        Assert.DoesNotContain("MembershipBenefitDefinition", sql);
        Assert.Contains("FORCE ROW LEVEL SECURITY", MembershipAssociationBaseline.RowSecurity("t_00000000000000000000000000000001"));
        Assert.Throws<ArgumentException>(() => MembershipAssociationBaseline.RowSecurity("public'; --"));
    }

    [Fact]
    public void Old_package_payload_is_rejected_instead_of_silently_granting_unlimited_usage()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<PackageInput>("""{"name":"Old","benefitLimits":[]}""", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<PackageInput>("""{"name":"MissingLimits"}""", options));
        var input = JsonSerializer.Deserialize<PackageInput>("""{"name":"New","aiQuestionsPerMonth":null,"maxOpenBusinessNeeds":0,"connectionRequestsPerMonth":3,"meetingRequestsPerMonth":4}""", options)!;
        Assert.Null(input.AiQuestionsPerMonth);
        Assert.Equal(0, input.MaxOpenBusinessNeeds);
        Assert.Equal(3, input.ConnectionRequestsPerMonth);
        Assert.Equal(4, input.MeetingRequestsPerMonth);
    }
}
