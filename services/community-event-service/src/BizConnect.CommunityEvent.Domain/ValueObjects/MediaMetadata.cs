using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.ValueObjects;
public sealed record MediaMetadata([property: System.Text.Json.Serialization.JsonRequired] ArticleMediaType MediaType, string? FileName = null, string? ObjectKey = null, string? ExternalUrl = null, int SortOrder = 0);
