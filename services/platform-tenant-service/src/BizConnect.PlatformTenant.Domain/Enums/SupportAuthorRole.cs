using System.Text.Json.Serialization;

namespace BizConnect.PlatformTenant.Domain.Enums;

[JsonConverter(typeof(SupportStringEnumConverter<SupportAuthorRole>))]
public enum SupportAuthorRole { AA, SA, BUSINESS, SYSTEM }
