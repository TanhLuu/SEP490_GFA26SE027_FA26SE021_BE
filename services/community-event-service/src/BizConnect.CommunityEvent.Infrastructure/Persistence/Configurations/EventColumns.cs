using BizConnect.CommunityEvent.Domain.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

internal static class EventColumns
{
    public static void Map<T>(EntityTypeBuilder<T> b, string table, string key)
        where T : class
    {
        b.ToTable(table);
        b.HasKey(key);
        b.Property<Guid>(key).ValueGeneratedNever();
        foreach (var p in typeof(T).GetProperties().Where(p => p.Name != "Schedule"))
        {
            var column = System.Text.RegularExpressions.Regex.Replace(p.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant();
            var mapped = b.Property(p.Name).HasColumnName(column);
            var type = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
            if (type == typeof(Guid))
                mapped.HasColumnType("uuid");
            if (type == typeof(DateTimeOffset))
                mapped.HasColumnType("timestamp with time zone");
            if (type == typeof(int))
                mapped.HasColumnType("integer");
            if (type == typeof(bool))
                mapped.HasColumnType("boolean");
            if (type == typeof(long))
                mapped.HasColumnType("bigint");
        }
    }
}
