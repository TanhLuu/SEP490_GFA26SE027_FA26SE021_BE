using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NotificationRecord = BizConnect.Notification.Domain.Entities.Notification;

namespace BizConnect.Notification.Infrastructure.Persistence.Configurations;

internal static class NotificationConfigurationSupport
{
    internal static void Text<T>(EntityTypeBuilder<T> builder, string property, int max, bool required = true) where T : class
    { builder.Property<string>(property).HasMaxLength(max).IsRequired(required); if (required) Check(builder, property.ToLowerInvariant() + "_text", property=="TopicCode" ? "topic_code IN ("+string.Join(",",BizConnect.Notification.Application.Features.InAppNotifications.NotificationTopicCatalog.Codes.Order(StringComparer.Ordinal).Select(c=>"'"+c+"'"))+")" : $"length(btrim({Snake(property)})) > 0"); }
    internal static void Enum<T, TEnum>(EntityTypeBuilder<T> builder, string property, string column, int max = 20) where T : class where TEnum : struct, Enum
    { builder.Property<TEnum>(property).HasConversion<string>().HasMaxLength(max); Check(builder, column, column + " IN (" + string.Join(',', System.Enum.GetNames<TEnum>().Select(v => "'" + v + "'")) + ")"); }
    internal static void Check<T>(EntityTypeBuilder<T> builder, string suffix, string sql) where T : class
    { builder.ToTable(t => t.HasCheckConstraint("ck_" + builder.Metadata.GetTableName() + "_" + suffix, sql)); }
    internal static string Snake(string name) => System.Text.RegularExpressions.Regex.Replace(name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant();
}
