namespace BizConnect.B2BNetworking.Domain.Enums;

[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<BusinessNeedStatus>))]
public enum BusinessNeedStatus { DRAFT, ACTIVE, PAUSED, CLOSED }
