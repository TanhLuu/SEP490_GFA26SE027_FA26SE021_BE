using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.ValueObjects;
public sealed record EventConfiguration(string Title, DateTimeOffset StartsAt, DateTimeOffset EndsAt, ContentVisibility Visibility = ContentVisibility.MEMBERS_ONLY, bool PaymentRequired = false, int? Capacity = null, DateTimeOffset? RegistrationOpensAt = null, DateTimeOffset? RegistrationClosesAt = null, string? Description = null, string? VenueName = null, string? AddressText = null, string? OnlineUrl = null, IReadOnlyList<EventScheduleInput>? Schedule = null, decimal? FeeAmount = null, EventFormat EventFormat = EventFormat.OFFLINE);
