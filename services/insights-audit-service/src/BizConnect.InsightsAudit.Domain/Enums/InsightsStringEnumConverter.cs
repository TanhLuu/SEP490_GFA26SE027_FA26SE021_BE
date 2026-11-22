using System.Text.Json.Serialization;
namespace BizConnect.InsightsAudit.Domain.Enums;

// Preserve string wire contracts even for nested payloads serialized with default options.
public sealed class InsightsStringEnumConverter<T>() : JsonStringEnumConverter<T>(null, false) where T : struct, Enum;
