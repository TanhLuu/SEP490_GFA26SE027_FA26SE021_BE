using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class PublicProfileModelTests
{
    [Fact]
    public void SettingsHavePrivateContactDefaultsAndNoPendingModelChanges()
    {
        using var db = new CompanyMembershipDbContext(new DbContextOptionsBuilder<CompanyMembershipDbContext>()
            .UseNpgsql("Host=localhost;Database=design;Username=design;Password=design").Options);
        Assert.False(db.Database.HasPendingModelChanges());
        var entity = db.Model.FindEntityType(typeof(Company))!;
        foreach (var field in new[] { nameof(Company.PublicShowDescription), nameof(Company.PublicShowFoundedDate) })
        {
            var property = entity.FindProperty(field)!;
            Assert.Equal(true, property.GetDefaultValue());
            // A false choice must be inserted explicitly rather than replaced with the true DB default.
            Assert.Equal(true, property.Sentinel);
        }
        foreach (var field in new[] { nameof(Company.PublicShowEmail), nameof(Company.PublicShowPhone), nameof(Company.PublicShowAddress) })
            Assert.Equal(false, entity.FindProperty(field)!.GetDefaultValue());
    }
}
