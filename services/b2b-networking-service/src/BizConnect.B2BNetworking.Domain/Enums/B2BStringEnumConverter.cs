namespace BizConnect.B2BNetworking.Domain.Enums;

public sealed class B2BStringEnumConverter<T>() : System.Text.Json.Serialization.JsonStringEnumConverter<T>(null, false) where T : struct, Enum;
