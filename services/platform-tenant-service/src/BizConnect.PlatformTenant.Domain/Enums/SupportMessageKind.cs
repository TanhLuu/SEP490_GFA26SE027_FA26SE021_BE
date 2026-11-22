using System.Text.Json.Serialization;

namespace BizConnect.PlatformTenant.Domain.Enums;

// REMINDER/AUTO_CLOSED are read-only history from earlier migrations, never created by the current workflow.
[JsonConverter(typeof(SupportStringEnumConverter<SupportMessageKind>))]
public enum SupportMessageKind { CREATED, REPLY, RESOLVE, REOPEN, REMINDER, AUTO_CLOSED }
