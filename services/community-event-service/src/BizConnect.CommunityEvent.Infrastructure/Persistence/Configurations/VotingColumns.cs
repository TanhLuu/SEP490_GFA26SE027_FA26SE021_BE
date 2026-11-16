using BizConnect.CommunityEvent.Domain.Voting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

internal static class VotingColumns
{
    public static void Map<T>(EntityTypeBuilder<T> builder, string table, string key)
        where T : class
    {
        builder.ToTable(table);
        builder.HasKey(key);
        builder.Property<Guid>(key).ValueGeneratedNever();
        foreach (var property in typeof(T).GetProperties().Where(p => p.PropertyType != typeof(IReadOnlyCollection<VotingOption>)))
        {
            var name = System.Text.RegularExpressions.Regex.Replace(property.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant();
            var mapped = builder.Property(property.Name).HasColumnName(name);
            var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            if (type == typeof(Guid))
                mapped.HasColumnType("uuid");
            if (type == typeof(DateTimeOffset))
                mapped.HasColumnType("timestamp with time zone");
            if (type == typeof(int))
                mapped.HasColumnType("integer");
            if (type == typeof(bool))
                mapped.HasColumnType("boolean");
        }
    }
}
