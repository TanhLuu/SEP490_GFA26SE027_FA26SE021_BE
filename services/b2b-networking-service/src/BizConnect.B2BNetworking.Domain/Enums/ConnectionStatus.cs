namespace BizConnect.B2BNetworking.Domain.Enums;

[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<ConnectionStatus>))]
public enum ConnectionStatus { PENDING, CONNECTED, DECLINED, BLOCKED, CLOSED, CANCELLED }
