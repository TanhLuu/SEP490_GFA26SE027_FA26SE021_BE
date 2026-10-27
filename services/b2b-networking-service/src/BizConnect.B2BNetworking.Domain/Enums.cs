namespace BizConnect.B2BNetworking.Domain;

// Stored by name (HasConversion<string>()); the database CHECK constraints list the same names.

[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<NeedType>))]
public enum NeedType { BUY, SELL }
[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<BusinessNeedStatus>))]
public enum BusinessNeedStatus { DRAFT, ACTIVE, PAUSED, CLOSED }
[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<CatalogItemKind>))]
public enum CatalogItemKind { PRODUCT, SERVICE }
[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<CatalogItemStatus>))]
public enum CatalogItemStatus { ACTIVE, HIDDEN }
[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<IntroducerType>))]
public enum IntroducerType { BUSINESS }
[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<IntroductionStatus>))]
public enum IntroductionStatus { PROPOSED, SENT, ACCEPTED, DECLINED, EXPIRED }
[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<ConnectionStatus>))]
public enum ConnectionStatus { PENDING, CONNECTED, DECLINED, BLOCKED, CLOSED, CANCELLED }
[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<ConnectionSourceType>))]
public enum ConnectionSourceType { BUSINESS_NEED, INTRODUCTION, EVENT, DIRECT }
[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<MeetingType>))]
public enum MeetingType { ONLINE, OFFLINE }
[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<MeetingStatus>))]
public enum MeetingStatus { PROPOSED, CONFIRMED, COMPLETED, CANCELLED, NO_SHOW }
[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<MeetingResponseStatus>))]
public enum MeetingResponseStatus { PENDING, ACCEPTED, DECLINED }
[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<ConversationStatus>))]
public enum ConversationStatus { ACTIVE, ARCHIVED, CLOSED }
[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<MessageType>))]
public enum MessageType { TEXT, SYSTEM, FILE }
[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<InboxStatus>))]
public enum InboxStatus { PENDING, PROCESSED, FAILED }
[System.Text.Json.Serialization.JsonConverter(typeof(B2BStringEnumConverter<OutboxStatus>))]
public enum OutboxStatus { PENDING, PROCESSING, PUBLISHED, FAILED }

public static class DomainEnum
{
    /// <summary>Parses an exact enum name from request text; anything else is the caller's rule violation.</summary>
    public static bool TryParse<T>(string? value, out T result) where T : struct, Enum =>
        Enum.TryParse(value, false, out result) && Enum.IsDefined(result) && value == result.ToString();
}

public sealed class B2BStringEnumConverter<T>() : System.Text.Json.Serialization.JsonStringEnumConverter<T>(null, false) where T : struct, Enum;
