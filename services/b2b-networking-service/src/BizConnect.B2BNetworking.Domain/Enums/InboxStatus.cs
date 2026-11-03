namespace BizConnect.B2BNetworking.Domain.Enums;

[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<InboxStatus>))]
public enum InboxStatus { PENDING, PROCESSED, FAILED }
