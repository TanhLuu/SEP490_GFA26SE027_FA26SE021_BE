using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;

namespace BizConnect.CommunityEvent.Domain.ValueObjects;
public sealed record EventScheduleInput(string Title, DateTimeOffset StartsAt, DateTimeOffset EndsAt, int SortOrder = 0, string? Description = null);
