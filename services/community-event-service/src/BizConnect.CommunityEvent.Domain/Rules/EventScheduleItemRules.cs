using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Events;

namespace BizConnect.CommunityEvent.Domain.Rules;
public static class EventScheduleItemRules
{
    internal static EventScheduleItem Create(Guid eventId, EventScheduleInput input, DateTimeOffset start, DateTimeOffset end)
    {
        if (input is null || string.IsNullOrWhiteSpace(input.Title) || input.Title.Trim().Length > 250 || input.SortOrder < 0 || input.StartsAt >= input.EndsAt || input.StartsAt < start || input.EndsAt > end)
            throw new InputValidationException("EVENT_SCHEDULE_INVALID", "schedule");
        InputValidation.Text(input.Title, 250, "schedule", required: true);
        InputValidation.Text(input.Description, 2000, "schedule", multiline: true);
        return new()
        {
            ScheduleItemId = Guid.NewGuid(),
            EventId = eventId,
            Title = input.Title.Trim(),
            Description = input.Description,
            StartsAt = input.StartsAt.ToUniversalTime(),
            EndsAt = input.EndsAt.ToUniversalTime(),
            SortOrder = input.SortOrder
        };
    }
}
