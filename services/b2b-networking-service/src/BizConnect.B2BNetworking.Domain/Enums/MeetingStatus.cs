namespace BizConnect.B2BNetworking.Domain.Enums;

[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<MeetingStatus>))]
public enum MeetingStatus { PROPOSED, CONFIRMED, COMPLETED, CANCELLED, NO_SHOW }
