namespace BizConnect.CommunityEvent.Domain.Events;

public sealed class EventStateException(string message = "Event operation conflicts with current state.") : Exception(message);
public sealed record EventScheduleInput(string Title, DateTimeOffset StartsAt, DateTimeOffset EndsAt, int SortOrder = 0, string? Description = null);
public sealed record EventConfiguration(string Title, DateTimeOffset StartsAt, DateTimeOffset EndsAt,
    string Visibility = "MEMBERS_ONLY", bool PaymentRequired = false, int? Capacity = null,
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
    public string Visibility { get; private set; } = null!;
    public string Status { get; private set; } = "DRAFT";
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
        if (Status != "DRAFT") throw new EventStateException("Published configuration is immutable.");
        ArgumentNullException.ThrowIfNull(c);
        if (string.IsNullOrWhiteSpace(c.Title) || c.Title.Trim().Length > 250) throw new ArgumentException("Invalid title.");
        if (c.StartsAt >= c.EndsAt || (c.RegistrationOpensAt is not null && c.RegistrationClosesAt is not null && c.RegistrationOpensAt >= c.RegistrationClosesAt) ||
            c.RegistrationClosesAt > c.StartsAt || c.RegistrationOpensAt >= c.StartsAt)
            throw new ArgumentException("Invalid event or registration window.");
        if (c.Capacity is <= 0) throw new ArgumentException("Capacity must be positive or null.");
        if (c.Visibility is not ("MEMBERS_ONLY" or "PUBLIC" or "TARGETED")) throw new ArgumentException("Invalid visibility.");
        if (c.VenueName?.Length > 200 || c.OnlineUrl?.Length > 1000) throw new ArgumentException("Location text is too long.");
        if (c.OnlineUrl is not null && (!Uri.TryCreate(c.OnlineUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http")))
            throw new ArgumentException("Online URL must use HTTP or HTTPS.");
        if (c.Schedule?.Count > 200) throw new ArgumentException("At most 200 schedule items supported.");
        var schedule = (c.Schedule ?? []).Select(i => EventScheduleItem.Create(EventId, i, c.StartsAt, c.EndsAt)).ToArray();
        Title = c.Title.Trim(); Description = c.Description; Visibility = c.Visibility; PaymentRequired = c.PaymentRequired;
        Capacity = c.Capacity; StartsAt = c.StartsAt.ToUniversalTime(); EndsAt = c.EndsAt.ToUniversalTime();
        RegistrationOpensAt = c.RegistrationOpensAt?.ToUniversalTime(); RegistrationClosesAt = c.RegistrationClosesAt?.ToUniversalTime();
        VenueName = c.VenueName; AddressText = c.AddressText; OnlineUrl = c.OnlineUrl;
        _schedule.Clear(); _schedule.AddRange(schedule); UpdatedAt = now.ToUniversalTime();
    }
    public void Transition(string operation, DateTimeOffset now)
    {
        var next = (Status, operation) switch
        {
            ("DRAFT", "publish") when Visibility != "TARGETED" => "PUBLISHED",
            ("PUBLISHED", "open") when Visibility != "TARGETED" => "OPEN",
            ("OPEN", "close") => "CLOSED",
            ("CLOSED", "complete") when now >= EndsAt => "COMPLETED",
            ("DRAFT" or "PUBLISHED" or "OPEN" or "CLOSED", "cancel") => "CANCELLED",
            _ => throw new EventStateException()
        };
        Status = next; UpdatedAt = now.ToUniversalTime();
    }
    public void EnsureRegistrationOpen(DateTimeOffset now)
    {
        if (Status != "OPEN" || Visibility == "TARGETED" || now >= StartsAt ||
            (RegistrationOpensAt is not null && now < RegistrationOpensAt) ||
            (RegistrationClosesAt is not null && now >= RegistrationClosesAt)) throw new EventStateException("Registration is closed.");
    }
    public void EnsureCanCancelRegistration(DateTimeOffset now)
    {
        if (Status == "COMPLETED" || (Status != "CANCELLED" && now >= StartsAt)) throw new EventStateException("Cancellation is closed.");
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
            input.StartsAt >= input.EndsAt || input.StartsAt < start || input.EndsAt > end) throw new ArgumentException("Invalid schedule item.");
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
