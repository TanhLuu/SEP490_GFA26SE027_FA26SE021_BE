namespace BizConnect.B2BNetworking.Domain.Enums;

[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<MessageType>))]
public enum MessageType { TEXT, SYSTEM, FILE }
