namespace BizConnect.B2BNetworking.Domain.Enums;

[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<IntroductionStatus>))]
public enum IntroductionStatus { PROPOSED, SENT, ACCEPTED, DECLINED, EXPIRED }
