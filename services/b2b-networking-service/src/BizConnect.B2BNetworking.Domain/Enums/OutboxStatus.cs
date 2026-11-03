namespace BizConnect.B2BNetworking.Domain.Enums;

[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<OutboxStatus>))]
public enum OutboxStatus { PENDING, PROCESSING, PUBLISHED, FAILED }
