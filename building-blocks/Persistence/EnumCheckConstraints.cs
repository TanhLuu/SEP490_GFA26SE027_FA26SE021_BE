using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace BizConnect.Persistence;

/// <summary>
/// Adds <c>column IN (...)</c> for every enum property stored by name (<c>HasConversion&lt;string&gt;()</c>), so the
/// database refuses values the code does not know. Columns that already have a CHECK constraint are left as they are.
/// Call at the end of <c>OnModelCreating</c>, after the entity configurations.
/// </summary>
public static class EnumCheckConstraints
{
    public static void Apply(ModelBuilder modelBuilder)
    {
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            if (entity.IsOwned() || entity.BaseType is not null || entity.GetTableName() is not { } table) continue;
            var store = StoreObjectIdentifier.Table(table, entity.GetSchema());
            foreach (var property in entity.GetProperties())
            {
                var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (!type.IsEnum || !StoredByName(property, type)) continue;
                if (property.GetColumnName(store) is not { } column) continue;
                var mentioned = new Regex($@"(^|[^A-Za-z0-9_]){Regex.Escape(column)}([^A-Za-z0-9_]|$)", RegexOptions.IgnoreCase);
                if (entity.GetCheckConstraints().Any(c => c.Sql is not null && mentioned.IsMatch(c.Sql))) continue;
                var values = string.Join(", ", Enum.GetNames(type).Select(name => $"'{name}'"));
                // NULL passes a CHECK on its own, so nullable columns need no extra clause.
                entity.AddCheckConstraint(Name(table, column), $"\"{column}\" IN ({values})");
            }
        }
    }

    /// <summary>HasConversion&lt;string&gt;() only records the provider type; an explicit EnumToStringConverter is also accepted.
    /// Any other converter (custom spellings) is skipped.</summary>
    private static bool StoredByName(IMutableProperty property, Type enumType) => property.GetValueConverter() switch
    {
        null => property.GetProviderClrType() == typeof(string),
        { } converter => converter.GetType().IsGenericType && converter.GetType().GetGenericTypeDefinition() == typeof(EnumToStringConverter<>)
            && converter.GetType().GetGenericArguments()[0] == enumType
    };

    private static string Name(string table, string column)
    {
        var name = $"ck_{table}_{column}_enum".ToLowerInvariant();
        return name.Length <= 63 ? name : name[..63];
    }
}
