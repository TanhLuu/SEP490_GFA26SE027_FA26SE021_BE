namespace BizConnect.B2BNetworking.Domain.Enums;

[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<MeetingType>))]
public enum MeetingType { ONLINE, OFFLINE }
