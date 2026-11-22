namespace BizConnect.B2BNetworking.Domain.Enums;

[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<ConversationStatus>))]
public enum ConversationStatus { ACTIVE, ARCHIVED, CLOSED }
