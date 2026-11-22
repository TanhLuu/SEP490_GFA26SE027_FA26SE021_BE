using System.Text.Json.Serialization;

namespace BizConnect.PlatformTenant.Domain.Enums;

public sealed class SupportStringEnumConverter<T>() : JsonStringEnumConverter<T>(null, false) where T : struct, Enum;
