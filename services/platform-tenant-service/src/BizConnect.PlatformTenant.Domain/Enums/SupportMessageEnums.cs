using System.Text.Json.Serialization;
namespace BizConnect.PlatformTenant.Domain.Enums;
public sealed class SupportStringEnumConverter<T>() : JsonStringEnumConverter<T>(null, false) where T : struct, Enum;
[JsonConverter(typeof(SupportStringEnumConverter<SupportMessageKind>))]
// REMINDER/AUTO_CLOSED are read-only history from earlier migrations, never created by the current workflow.
public enum SupportMessageKind { CREATED, REPLY, RESOLVE, REOPEN, REMINDER, AUTO_CLOSED }
[JsonConverter(typeof(SupportStringEnumConverter<SupportAuthorRole>))]
public enum SupportAuthorRole { AA, SA, BUSINESS, SYSTEM }
