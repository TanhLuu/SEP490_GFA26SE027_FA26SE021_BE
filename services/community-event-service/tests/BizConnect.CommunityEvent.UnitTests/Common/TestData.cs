using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.ValueObjects;
namespace BizConnect.CommunityEvent.UnitTests.Common;
internal static class TestData
{
    public static readonly Guid Tenant = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid Account = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid Company = Guid.Parse("33333333-3333-3333-3333-333333333333");
    public static readonly Guid Membership = Guid.Parse("44444444-4444-4444-4444-444444444444");
    public static readonly DateTimeOffset Now = new(2026, 11, 3, 3, 0, 0, TimeSpan.Zero);
    public static Article Article(ArticleStatus status = ArticleStatus.DRAFT, ContentVisibility visibility = ContentVisibility.PUBLIC, IReadOnlyList<MediaMetadata>? media = null)
    {
        var a = ArticleRules.Create(Tenant, Account, "Business news", "Summary", "Body", visibility, media ?? [], Now.AddHours(-1));
        a.Version = 1;
        if (status is ArticleStatus.PUBLISHED or ArticleStatus.ARCHIVED) ArticleRules.Publish(a, Now.AddMinutes(-30));
        if (status == ArticleStatus.ARCHIVED) ArticleRules.Archive(a, Now.AddMinutes(-10));
        return a;
    }
    public static EventConfiguration EventConfig() => new("Business meeting", Now.AddHours(2), Now.AddHours(4), ContentVisibility.PUBLIC, Capacity: 2, VenueName: "Hall", AddressText: "1 Main Street");
    public static Event Event(EventStatus status = EventStatus.DRAFT, bool paid = false)
    {
        var e = EventRules.Create(Tenant, Account, EventConfig() with { PaymentRequired = paid, FeeAmount = paid ? 150000m : null }, Now.AddDays(-1));
        e.Version = 1;
        if (status is EventStatus.PUBLISHED or EventStatus.OPEN or EventStatus.CLOSED or EventStatus.COMPLETED) EventRules.Transition(e, "publish", Now);
        if (status is EventStatus.OPEN or EventStatus.CLOSED or EventStatus.COMPLETED) EventRules.Transition(e, "open", Now);
        if (status is EventStatus.CLOSED or EventStatus.COMPLETED) EventRules.Transition(e, "close", Now);
        if (status == EventStatus.COMPLETED) EventRules.Transition(e, "complete", e.EndsAt);
        if (status == EventStatus.CANCELLED) EventRules.Transition(e, "cancel", Now);
        return e;
    }
    public static EventRegistration Registration(Event e, long occupied = 0)
    {
        var r = EventRegistrationRules.Create(e, Account, Company, Membership, occupied, Now); r.Version = 1; return r;
    }
}
