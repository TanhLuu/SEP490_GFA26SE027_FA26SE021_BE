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

    /// <summary>Every event states its number of seats; an unlimited one could take more people, and fees, than it can hold.</summary>
    private static void EnsureCapacity(int? capacity) =>
        InputValidation.Require(capacity is > 0, "EVENT_CAPACITY_INVALID", "capacity");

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

    /// <summary>A draft is discarded freely; a published event is cancelled only with a reason, which registrants are told.</summary>
    public static void Cancel(Event entity, string? reason, DateTimeOffset now)
    {
        var clean = InputValidation.Text(reason, 500, "reason", required: entity.Status != EventStatus.DRAFT, multiline: true);
        Transition(entity, "cancel", now);
        entity.CancellationReason = clean;
    }

    public static void Update(Event entity, EventConfiguration c, DateTimeOffset now)
    {
        // A published event changes through UpdatePublished, which keeps its announced terms.
        if (entity.Status != EventStatus.DRAFT)
            throw new EventStateException("Published configuration is immutable.");
        Apply(entity, c, now);
    }

    /// <summary>Edits after publishing, until the event ends: wording, place, schedule and capacity (never below the seats
    /// already taken); the times only before the event starts. Fee and audience stay as announced because registrations
    /// and payments depend on them. Returns whether the time or place changed, which registrants must be told.</summary>
    public static bool UpdatePublished(Event entity, EventConfiguration c, long occupied, DateTimeOffset now)
    {
        if (entity.Status is not (EventStatus.PUBLISHED or EventStatus.OPEN or EventStatus.CLOSED))
            throw new EventStateException("Published configuration is immutable.");
        ArgumentNullException.ThrowIfNull(c);
        if (now >= entity.EndsAt)
            throw new EventStateException(code: "EVENT_ENDED");
        if (entity.EventFormat != c.EventFormat)
            throw new EventStateException(code: "EVENT_FORMAT_LOCKED");
        if (now >= entity.StartsAt && entity.EventFormat == EventFormat.OFFLINE &&
            (entity.VenueName != c.VenueName?.Trim() || entity.AddressText != c.AddressText?.Trim()))
            throw new EventStateException(code: "EVENT_LOCATION_LOCKED");
        if (c.PaymentRequired != entity.PaymentRequired || c.PaymentRequired && c.FeeAmount != entity.FeeAmount || c.Visibility != entity.Visibility)
            throw new EventStateException("Fee and audience cannot change after publishing.", "EVENT_PUBLISHED_TERMS_LOCKED");
        var timesChanged = c.StartsAt.ToUniversalTime() != entity.StartsAt || c.EndsAt.ToUniversalTime() != entity.EndsAt ||
            c.RegistrationOpensAt?.ToUniversalTime() != entity.RegistrationOpensAt || c.RegistrationClosesAt?.ToUniversalTime() != entity.RegistrationClosesAt;
        if (timesChanged && (now >= entity.StartsAt || c.StartsAt <= now))
            throw new EventStateException("Times cannot change once the event has started.", "EVENT_STARTED_TIMES_LOCKED");
        // A closed registration is not reopened by moving its window; the rest of the event can still be edited.
        if (entity.Status == EventStatus.CLOSED && (c.RegistrationOpensAt?.ToUniversalTime() != entity.RegistrationOpensAt || c.RegistrationClosesAt?.ToUniversalTime() != entity.RegistrationClosesAt))
            throw new EventStateException("Registration times cannot change once registration has closed.", "EVENT_REGISTRATION_TIMES_LOCKED");
        if (c.Capacity is { } capacity && capacity < occupied)
            throw new InputValidationException("EVENT_CAPACITY_BELOW_TAKEN", "capacity");
        var before = (entity.StartsAt, entity.EndsAt, entity.VenueName, entity.AddressText, entity.OnlineUrl);
        Apply(entity, c, now);
        // The reminder belongs to the start time: a new one is reminded again a day ahead. Less than a day before it, the
        // notice of the change is the reminder.
        if (before.StartsAt != entity.StartsAt)
            entity.ReminderSentAt = entity.StartsAt - now <= CommunityReminderRules.Lead ? now.ToUniversalTime() : null;
        return before != (entity.StartsAt, entity.EndsAt, entity.VenueName, entity.AddressText, entity.OnlineUrl);
    }

    private static void ValidateLocation(EventFormat format, string? venue, string? address, string? url, bool required)
    {
        if (format == EventFormat.OFFLINE)
        {
            InputValidation.Require(url is null, "EVENT_FORMAT_MISMATCH", "onlineUrl");
            if (required)
            {
                InputValidation.Require(!string.IsNullOrWhiteSpace(venue), "EVENT_LOCATION_REQUIRED", "venueName");
                InputValidation.Require(!string.IsNullOrWhiteSpace(address), "EVENT_LOCATION_REQUIRED", "addressText");
            }
            return;
        }

        InputValidation.Require(format == EventFormat.ONLINE, "EVENT_FORMAT_INVALID", "eventFormat");
        InputValidation.Require(venue is null && address is null, "EVENT_FORMAT_MISMATCH", "eventFormat");
        if (required)
            InputValidation.Require(!string.IsNullOrWhiteSpace(url), "EVENT_LINK_REQUIRED", "onlineUrl");
        if (url is not null && (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || string.IsNullOrEmpty(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo)))
            throw new InputValidationException("EVENT_URL_INVALID", "onlineUrl");
    }

    private static void Apply(Event entity, EventConfiguration c, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(c);
        InputValidation.Text(c.Title, 250, "title", required: true);
        InputValidation.Text(c.Description, 10000, "description", multiline: true);
        var address = InputValidation.Text(c.AddressText, 500, "addressText");
        var venue = InputValidation.Text(c.VenueName, 200, "venueName");
        var onlineUrl = InputValidation.Text(c.OnlineUrl, 1000, "onlineUrl");
        if (c.StartsAt >= c.EndsAt || (c.RegistrationOpensAt is not null && c.RegistrationClosesAt is not null && c.RegistrationOpensAt >= c.RegistrationClosesAt) || c.RegistrationClosesAt > c.StartsAt || c.RegistrationOpensAt >= c.StartsAt)
            throw new InputValidationException("EVENT_TIME_INVALID", "endsAt");
        EnsureCapacity(c.Capacity);
        if (c.Visibility is not (ContentVisibility.MEMBERS_ONLY or ContentVisibility.PUBLIC))
            throw new InputValidationException("EVENT_VISIBILITY_INVALID", "visibility");
        ValidateLocation(c.EventFormat, venue, address, onlineUrl, entity.Status != EventStatus.DRAFT);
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
        entity.EventFormat = c.EventFormat;
        entity.VenueName = venue;
        entity.AddressText = address;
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
            EnsureCapacity(entity.Capacity);
            InputValidation.Require(entity.StartsAt > now, "EVENT_TIME_INVALID", "startsAt");
            InputValidation.Require(entity.RegistrationClosesAt is null || entity.RegistrationClosesAt > now, "EVENT_REGISTRATION_EXPIRED", "registrationClosesAt");
            ValidateLocation(entity.EventFormat, entity.VenueName, entity.AddressText, entity.OnlineUrl, required: true);
        }

        // To open earlier than scheduled, the organizer moves the opening time.
        if (entity.Status == EventStatus.PUBLISHED && operation == "open" && entity.RegistrationOpensAt > now)
            throw new EventStateException("Registration opens at its scheduled time.", "EVENT_REGISTRATION_NOT_YET_OPEN");
        var next = (entity.Status, operation) switch
        {
            (EventStatus.DRAFT, "publish") => entity.RegistrationOpensAt is null ? EventStatus.OPEN : EventStatus.PUBLISHED,
            (EventStatus.PUBLISHED, "open")when now < entity.StartsAt && (entity.RegistrationClosesAt is null || now < entity.RegistrationClosesAt) => EventStatus.OPEN,
            (EventStatus.OPEN, "close") => EventStatus.CLOSED,
            // A published event whose registration never opened is closed once it starts, so it can still complete.
            (EventStatus.PUBLISHED, "close")when now >= entity.StartsAt => EventStatus.CLOSED,
            (EventStatus.CLOSED, "complete")when now >= entity.EndsAt => EventStatus.COMPLETED,
            (EventStatus.DRAFT or EventStatus.PUBLISHED or EventStatus.OPEN or EventStatus.CLOSED, "cancel") => entity.PaymentRequired && entity.Status != EventStatus.DRAFT
                ? EventStatus.CANCELLING : EventStatus.CANCELLED,
            (EventStatus.CANCELLING, "finish-cancellation") => EventStatus.CANCELLED,
            _ => throw new EventStateException()};
        entity.Status = next;
        entity.UpdatedAt = now.ToUniversalTime();
    }

    /// <summary>Whether inviting to the event still makes sense: registration is open, or opens later.</summary>
    public static bool AcceptsOrWillAcceptRegistrations(Event entity, DateTimeOffset now) =>
        entity.Status is EventStatus.PUBLISHED or EventStatus.OPEN && now < entity.StartsAt && (entity.RegistrationClosesAt is null || now < entity.RegistrationClosesAt);

    /// <summary>Open, also in the moments before the scheduled opening is carried out.</summary>
    public static bool RegistrationOpen(Event entity, DateTimeOffset now) =>
        AcceptsOrWillAcceptRegistrations(entity, now) && (entity.Status == EventStatus.OPEN || entity.RegistrationOpensAt <= now);

    public static void EnsureRegistrationOpen(Event entity, DateTimeOffset now)
    {
        if (entity.Status != EventStatus.OPEN || now >= entity.StartsAt || (entity.RegistrationOpensAt is not null && now < entity.RegistrationOpensAt) || (entity.RegistrationClosesAt is not null && now >= entity.RegistrationClosesAt))
            throw new EventStateException("Registration is closed.");
    }

    public static void EnsureCanCancelRegistration(Event entity, DateTimeOffset now)
    {
        if (entity.Status is EventStatus.COMPLETED or EventStatus.CANCELLING || (entity.Status != EventStatus.CANCELLED && now >= entity.StartsAt))
            throw new EventStateException("Cancellation is closed.");
    }
}
