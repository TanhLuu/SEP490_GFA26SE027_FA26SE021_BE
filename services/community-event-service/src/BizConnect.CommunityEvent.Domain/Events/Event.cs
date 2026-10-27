namespace BizConnect.CommunityEvent.Domain.Events;

public sealed class EventStateException(string message = "Event operation conflicts with current state.") : Exception(message);
public sealed record EventScheduleInput(string Title, DateTimeOffset StartsAt, DateTimeOffset EndsAt, int SortOrder = 0, string? Description = null);
public sealed record EventConfiguration(string Title, DateTimeOffset StartsAt, DateTimeOffset EndsAt,
    ContentVisibility Visibility = ContentVisibility.MEMBERS_ONLY, bool PaymentRequired = false, int? Capacity = null,
    DateTimeOffset? RegistrationOpensAt = null, DateTimeOffset? RegistrationClosesAt = null,
    string? Description = null, string? VenueName = null, string? AddressText = null, string? OnlineUrl = null,
    IReadOnlyList<EventScheduleInput>? Schedule = null);

public sealed class Event
{
    private readonly List<EventScheduleItem> _schedule = [];
    private Event() { }
    public Guid EventId { get; private set; }
    public Guid TenantId { get; private set; }
    public string Title { get; private set; } = null!;
    public string? Description { get; private set; }
    public ContentVisibility Visibility { get; private set; }
    public EventStatus Status { get; private set; } = EventStatus.DRAFT;
    public string? VenueName { get; private set; }
    public string? AddressText { get; private set; }
    public string? OnlineUrl { get; private set; }
    public int? Capacity { get; private set; }
    public DateTimeOffset? RegistrationOpensAt { get; private set; }
    public DateTimeOffset? RegistrationClosesAt { get; private set; }
    public DateTimeOffset StartsAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }
    public bool PaymentRequired { get; private set; }
    public Guid CreatedByAccountId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public long Version { get; private set; }
    public IReadOnlyCollection<EventScheduleItem> Schedule => _schedule.AsReadOnly();

    public static Event Create(Guid tenant, Guid actor, EventConfiguration config, DateTimeOffset now)
    {
        if (tenant == Guid.Empty || actor == Guid.Empty) throw new ArgumentException("Valid identifiers required.");
        var e = new Event { EventId = Guid.NewGuid(), TenantId = tenant, CreatedByAccountId = actor, CreatedAt = now.ToUniversalTime() };
        e.Update(config, now);
        return e;
    }
    public void CheckVersion(long version)
    {
        if (version <= 0 || version != Version) throw new EventStateException("Stale event version.");
    }
    public void Update(EventConfiguration c, DateTimeOffset now)
    {
        // No approved safe post-publication structural edit policy exists yet.
        if (Status != EventStatus.DRAFT) throw new EventStateException("Published configuration is immutable.");
        ArgumentNullException.ThrowIfNull(c);
        InputValidation.Text(c.Title, 250, "title", required: true);
        InputValidation.Text(c.Description, 10000, "description", multiline: true);
        InputValidation.Text(c.AddressText, 500, "addressText");
        InputValidation.Text(c.VenueName, 200, "venueName");
        var onlineUrl = InputValidation.Text(c.OnlineUrl, 1000, "onlineUrl");
        if (c.StartsAt >= c.EndsAt || (c.RegistrationOpensAt is not null && c.RegistrationClosesAt is not null && c.RegistrationOpensAt >= c.RegistrationClosesAt) ||
            c.RegistrationClosesAt > c.StartsAt || c.RegistrationOpensAt >= c.StartsAt)
            throw new InputValidationException("EVENT_TIME_INVALID", "endsAt");
        if (c.Capacity is <= 0) throw new InputValidationException("EVENT_CAPACITY_INVALID", "capacity");
        if (c.Visibility is not (ContentVisibility.MEMBERS_ONLY or ContentVisibility.PUBLIC)) throw new InputValidationException("EVENT_VISIBILITY_INVALID", "visibility");
        if (onlineUrl is not null && (!Uri.TryCreate(onlineUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http") || !string.IsNullOrEmpty(uri.UserInfo)))
            throw new InputValidationException("EVENT_URL_INVALID", "onlineUrl");
        if (c.Schedule?.Count > 200) throw new InputValidationException("EVENT_SCHEDULE_INVALID", "schedule");
        var schedule = (c.Schedule ?? []).Select(i => EventScheduleItem.Create(EventId, i, c.StartsAt, c.EndsAt)).ToArray();
        Title = c.Title.Trim(); Description = c.Description; Visibility = c.Visibility; PaymentRequired = c.PaymentRequired;
        Capacity = c.Capacity; StartsAt = c.StartsAt.ToUniversalTime(); EndsAt = c.EndsAt.ToUniversalTime();
        RegistrationOpensAt = c.RegistrationOpensAt?.ToUniversalTime(); RegistrationClosesAt = c.RegistrationClosesAt?.ToUniversalTime();
        VenueName = c.VenueName; AddressText = c.AddressText; OnlineUrl = onlineUrl;
        _schedule.Clear(); _schedule.AddRange(schedule); UpdatedAt = now.ToUniversalTime();
    }
    public void Transition(string operation, DateTimeOffset now)
    {
        if (Status == EventStatus.DRAFT && operation == "publish")
        {
            InputValidation.Require(StartsAt > now, "EVENT_TIME_INVALID", "startsAt");
            InputValidation.Require(!string.IsNullOrWhiteSpace(VenueName) || !string.IsNullOrWhiteSpace(AddressText) || !string.IsNullOrWhiteSpace(OnlineUrl),
                "EVENT_LOCATION_REQUIRED", "venueName");
        }
        var next = (Status, operation) switch
        {
            (EventStatus.DRAFT, "publish") => EventStatus.PUBLISHED,
            (EventStatus.PUBLISHED, "open") when now < StartsAt && (RegistrationClosesAt is null || now < RegistrationClosesAt) => EventStatus.OPEN,
            (EventStatus.OPEN, "close") => EventStatus.CLOSED,
            (EventStatus.CLOSED, "complete") when now >= EndsAt => EventStatus.COMPLETED,
            (EventStatus.DRAFT or EventStatus.PUBLISHED or EventStatus.OPEN or EventStatus.CLOSED, "cancel") => EventStatus.CANCELLED,
            _ => throw new EventStateException()
        };
        Status = next; UpdatedAt = now.ToUniversalTime();
    }
    public void EnsureRegistrationOpen(DateTimeOffset now)
    {
        if (Status != EventStatus.OPEN || now >= StartsAt ||
            (RegistrationOpensAt is not null && now < RegistrationOpensAt) ||
            (RegistrationClosesAt is not null && now >= RegistrationClosesAt)) throw new EventStateException("Registration is closed.");
    }
    public void EnsureCanCancelRegistration(DateTimeOffset now)
    {
        if (Status == EventStatus.COMPLETED || (Status != EventStatus.CANCELLED && now >= StartsAt)) throw new EventStateException("Cancellation is closed.");
    }
}

public sealed class EventScheduleItem
{
    private EventScheduleItem() { }
    public Guid ScheduleItemId { get; private set; }
    public Guid EventId { get; private set; }
    public string Title { get; private set; } = null!;
    public string? Description { get; private set; }
    public DateTimeOffset StartsAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }
    public int SortOrder { get; private set; }
    internal static EventScheduleItem Create(Guid eventId, EventScheduleInput input, DateTimeOffset start, DateTimeOffset end)
    {
        if (input is null || string.IsNullOrWhiteSpace(input.Title) || input.Title.Trim().Length > 250 ||
            input.SortOrder < 0 || input.StartsAt >= input.EndsAt || input.StartsAt < start || input.EndsAt > end) throw new InputValidationException("EVENT_SCHEDULE_INVALID", "schedule");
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
