namespace BizConnect.B2BNetworking.Domain.Enums;

[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<MeetingResponseStatus>))]
public enum MeetingResponseStatus { PENDING, ACCEPTED, DECLINED }
