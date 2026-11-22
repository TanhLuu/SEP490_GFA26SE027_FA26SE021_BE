using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;

namespace BizConnect.CommunityEvent.Domain.Rules;
public static class EventRules
{
    public static decimal? Fee(bool required, decimal? amount)
    {
        if (required && (amount is null or < 1000 or > 50000000 || amount != decimal.Truncate(amount.Value)))
            throw new InputValidationException("INVALID_EVENT_FEE", "feeAmount");
        return required ? amount : null;
    }

    public static Event Create(Guid tenant, Guid actor, EventConfiguration config, DateTimeOffset now)
    {
        if (tenant == Guid.Empty || actor == Guid.Empty)
            throw new ArgumentException("Valid identifiers required.");
        var e = new Event
        {
            EventId = Guid.NewGuid(),
            TenantId = tenant,
            CreatedByAccountId = actor,
            CreatedAt = now.ToUniversalTime()
        };
        EventRules.Update(e, config, now);
        return e;
    }

    public static void CheckVersion(Event entity, long version)
    {
        if (version <= 0 || version != entity.Version)
            throw new EventStateException("Stale event version.");
    }

    public static void Update(Event entity, EventConfiguration c, DateTimeOffset now)
    {
        // No approved safe post-publication structural edit policy exists yet.
        if (entity.Status != EventStatus.DRAFT)
            throw new EventStateException("Published configuration is immutable.");
        ArgumentNullException.ThrowIfNull(c);
        InputValidation.Text(c.Title, 250, "title", required: true);
        InputValidation.Text(c.Description, 10000, "description", multiline: true);
        InputValidation.Text(c.AddressText, 500, "addressText");
        InputValidation.Text(c.VenueName, 200, "venueName");
        var onlineUrl = InputValidation.Text(c.OnlineUrl, 1000, "onlineUrl");
        if (c.StartsAt >= c.EndsAt || (c.RegistrationOpensAt is not null && c.RegistrationClosesAt is not null && c.RegistrationOpensAt >= c.RegistrationClosesAt) || c.RegistrationClosesAt > c.StartsAt || c.RegistrationOpensAt >= c.StartsAt)
            throw new InputValidationException("EVENT_TIME_INVALID", "endsAt");
        if (c.Capacity is <= 0)
            throw new InputValidationException("EVENT_CAPACITY_INVALID", "capacity");
        if (c.Visibility is not (ContentVisibility.MEMBERS_ONLY or ContentVisibility.PUBLIC))
            throw new InputValidationException("EVENT_VISIBILITY_INVALID", "visibility");
        if (onlineUrl is not null && (!Uri.TryCreate(onlineUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http") || !string.IsNullOrEmpty(uri.UserInfo)))
            throw new InputValidationException("EVENT_URL_INVALID", "onlineUrl");
        if (c.Schedule?.Count > 200)
            throw new InputValidationException("EVENT_SCHEDULE_INVALID", "schedule");
        var schedule = (c.Schedule ?? []).Select(i => EventScheduleItemRules.Create(entity.EventId, i, c.StartsAt, c.EndsAt)).ToArray();
        var fee = Fee(c.PaymentRequired, c.FeeAmount);
        entity.Title = c.Title.Trim();
        entity.Description = c.Description;
        entity.Visibility = c.Visibility;
        entity.PaymentRequired = c.PaymentRequired;
        entity.FeeAmount = fee;
        entity.Capacity = c.Capacity;
        entity.StartsAt = c.StartsAt.ToUniversalTime();
        entity.EndsAt = c.EndsAt.ToUniversalTime();
        entity.RegistrationOpensAt = c.RegistrationOpensAt?.ToUniversalTime();
        entity.RegistrationClosesAt = c.RegistrationClosesAt?.ToUniversalTime();
        entity.VenueName = c.VenueName;
        entity.AddressText = c.AddressText;
        entity.OnlineUrl = onlineUrl;
        entity._schedule.Clear();
        entity._schedule.AddRange(schedule);
        entity.UpdatedAt = now.ToUniversalTime();
    }

    public static void Transition(Event entity, string operation, DateTimeOffset now)
    {
        if (entity.Status == EventStatus.DRAFT && operation == "publish")
        {
            Fee(entity.PaymentRequired, entity.FeeAmount);
            InputValidation.Require(entity.StartsAt > now, "EVENT_TIME_INVALID", "startsAt");
            InputValidation.Require(!string.IsNullOrWhiteSpace(entity.VenueName) || !string.IsNullOrWhiteSpace(entity.AddressText) || !string.IsNullOrWhiteSpace(entity.OnlineUrl), "EVENT_LOCATION_REQUIRED", "venueName");
        }

        var next = (entity.Status, operation) switch
        {
            (EventStatus.DRAFT, "publish") => EventStatus.PUBLISHED,
            (EventStatus.PUBLISHED, "open")when now < entity.StartsAt && (entity.RegistrationClosesAt is null || now < entity.RegistrationClosesAt) => EventStatus.OPEN,
            (EventStatus.OPEN, "close") => EventStatus.CLOSED,
            (EventStatus.CLOSED, "complete")when now >= entity.EndsAt => EventStatus.COMPLETED,
            (EventStatus.DRAFT or EventStatus.PUBLISHED or EventStatus.OPEN or EventStatus.CLOSED, "cancel") => EventStatus.CANCELLED,
            _ => throw new EventStateException()};
        entity.Status = next;
        entity.UpdatedAt = now.ToUniversalTime();
    }

    public static void EnsureRegistrationOpen(Event entity, DateTimeOffset now)
    {
        if (entity.Status != EventStatus.OPEN || now >= entity.StartsAt || (entity.RegistrationOpensAt is not null && now < entity.RegistrationOpensAt) || (entity.RegistrationClosesAt is not null && now >= entity.RegistrationClosesAt))
            throw new EventStateException("Registration is closed.");
    }

    public static void EnsureCanCancelRegistration(Event entity, DateTimeOffset now)
    {
        if (entity.Status == EventStatus.COMPLETED || (entity.Status != EventStatus.CANCELLED && now >= entity.StartsAt))
            throw new EventStateException("Cancellation is closed.");
    }
}
