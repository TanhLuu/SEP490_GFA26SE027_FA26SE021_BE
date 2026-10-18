using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.InApp;
using Xunit;

namespace BizConnect.Notification.UnitTests;

public sealed class InAppNotificationServiceTests
{
    private const string Company = "company-membership-service";
    private static readonly Guid Account = Guid.NewGuid();

    [Theory]
    [InlineData("B2B_CONNECTION_UPDATED")]
    [InlineData("B2B_MEETING_UPDATED")]
    [InlineData("B2B_MESSAGE")]
    [InlineData("B2B_INTRODUCTION")]
    public async Task B2BTopicsAreDurableDeduplicatedAndRejectOtherProducers(string topic)
    {
        var publisher = new FakePublisher();
        var service = new InAppNotificationService(new FakeStore(), publisher, TimeProvider.System);
        var request = Request(topic) with { TenantId = null, ObjectType = "B2B_CONNECTION" };
        Assert.False((await service.CreateAsync("b2b-networking-service", request, default)).Duplicate);
        Assert.True((await service.CreateAsync("b2b-networking-service", request, default)).Duplicate);
        Assert.Single(publisher.Published);
        await Assert.ThrowsAsync<AdminFault>(() => service.CreateAsync(Company, request, default));
    }

    [Fact]
    public async Task PlatformRenewalNoticeIsDeduplicatedAndRestrictedToPlatform()
    {
        var publisher = new FakePublisher();
        var service = new InAppNotificationService(new FakeStore(), publisher, TimeProvider.System);
        var request = Request("PLATFORM_SUBSCRIPTION_RENEWAL_DUE") with { ObjectType = "PLATFORM_SUBSCRIPTION" };
        Assert.False((await service.CreateAsync("platform-tenant-service", request, default)).Duplicate);
        Assert.True((await service.CreateAsync("platform-tenant-service", request, default)).Duplicate);
        Assert.Single(publisher.Published);
        await Assert.ThrowsAsync<AdminFault>(() => service.CreateAsync(Company, request, default));
    }

    private static InAppNotificationRequest Request(string topic = InAppTopics.MembershipActivated, params Guid[] recipients) =>
        new(Guid.NewGuid(), topic, Guid.NewGuid(), "Hội viên đã kích hoạt", "Gói hội viên đã được thanh toán.",
            "MEMBERSHIP", Guid.NewGuid(), recipients.Length == 0 ? [Account] : recipients);

    [Fact]
    public async Task MembershipLifecycleChangesAreDurableAndDeduplicated()
    {
        var publisher = new FakePublisher();
        var service = new InAppNotificationService(new FakeStore(), publisher, TimeProvider.System);
        var request = Request("MEMBERSHIP_STATUS_CHANGED");
        await service.CreateAsync(Company, request, default);
        Assert.True((await service.CreateAsync(Company, request, default)).Duplicate);
        Assert.Single(publisher.Published);
    }

    [Fact]
    public async Task PlatformCompanyStatusNoticeHasNoTenantAndOnlyCompanyMayRaiseIt()
    {
        var publisher = new FakePublisher();
        var service = new InAppNotificationService(new FakeStore(), publisher, TimeProvider.System);
        var request = Request("COMPANY_STATUS_CHANGED") with { TenantId = null, ObjectType = "COMPANY" };
        Assert.False((await service.CreateAsync(Company, request, default)).Duplicate);
        Assert.Single(publisher.Published);
        await Assert.ThrowsAsync<AdminFault>(() => service.CreateAsync("community-event-service", request with { EventId = Guid.NewGuid() }, default));
    }

    [Fact]
    public async Task CreatedNotificationsArePublishedOnce_ReplaysAreNot()
    {
        var store = new FakeStore(); var publisher = new FakePublisher();
        var service = new InAppNotificationService(store, publisher, TimeProvider.System);
        var request = Request();
        var first = await service.CreateAsync(Company, request, default);
        var replay = await service.CreateAsync(Company, request, default);
        Assert.False(first.Duplicate); Assert.True(replay.Duplicate);
        Assert.Single(publisher.Published);
    }

    [Fact]
    public async Task APublishFailureNeverLosesTheStoredNotification()
    {
        var service = new InAppNotificationService(new FakeStore(), new FakePublisher { Fail = true }, TimeProvider.System);
        var result = await service.CreateAsync(Company, Request(), default);
        Assert.Equal(1, result.Recipients);
    }

    [Theory]
    [InlineData("community-event-service", "MEMBERSHIP_STATUS_CHANGED")]
    [InlineData("community-event-service", InAppTopics.MembershipActivated)]
    [InlineData(Company, InAppTopics.EventPublished)]
    [InlineData(Company, "UNKNOWN_TOPIC")]
    [InlineData(Company, "SUPPORT_UPDATED")]
    [InlineData(Company, "ARTICLE_PUBLISHED")]
    [InlineData(Company, "SURVEY_OPENED")]
    [InlineData("platform-tenant-service", InAppTopics.MembershipActivated)]
    public async Task AProducerMayRaiseOnlyItsOwnTopics(string producer, string topic)
    {
        var service = new InAppNotificationService(new FakeStore(), new FakePublisher(), TimeProvider.System);
        var error = await Assert.ThrowsAsync<AdminFault>(() => service.CreateAsync(producer, Request(topic), default));
        Assert.Equal("IN_APP_NOTIFICATION_INVALID", error.Code);
    }

    [Fact]
    public async Task Platform_support_updates_use_the_existing_durable_inbox()
    {
        var store = new FakeStore();
        var publisher = new FakePublisher();
        var service = new InAppNotificationService(store, publisher, TimeProvider.System);
        var result = await service.CreateAsync("platform-tenant-service", Request("SUPPORT_UPDATED"), default);
        Assert.Equal(1,result.Recipients);
        Assert.Single(publisher.Published);
    }

    [Fact]
    public async Task Article_publication_replay_notifies_once()
    {
        var publisher=new FakePublisher();var service=new InAppNotificationService(new FakeStore(),publisher,TimeProvider.System);
        var request=Request("ARTICLE_PUBLISHED") with {ObjectType="ARTICLE"};
        await service.CreateAsync("community-event-service",request,default);
        var replay=await service.CreateAsync("community-event-service",request,default);
        Assert.True(replay.Duplicate);Assert.Single(publisher.Published);
    }

    [Fact]
    public async Task Survey_opening_notifies_once_for_the_community_producer()
    {
        var publisher = new FakePublisher();
        var service = new InAppNotificationService(new FakeStore(), publisher, TimeProvider.System);
        var request = Request("SURVEY_OPENED") with { ObjectType = "SURVEY" };
        var created = await service.CreateAsync("community-event-service", request, default);
        Assert.False(created.Duplicate);
        Assert.True((await service.CreateAsync("community-event-service", request, default)).Duplicate);
        Assert.Single(publisher.Published);
    }

    [Fact]
    public async Task RecipientsMustBeDistinctAndBounded()
    {
        var service = new InAppNotificationService(new FakeStore(), new FakePublisher(), TimeProvider.System);
        await Assert.ThrowsAsync<AdminFault>(() => service.CreateAsync(Company, Request(InAppTopics.MembershipActivated, Account, Account), default));
        await Assert.ThrowsAsync<AdminFault>(() => service.CreateAsync(Company,
            Request(InAppTopics.MembershipActivated, Enumerable.Range(0, InAppNotificationService.MaxRecipients + 1).Select(_ => Guid.NewGuid()).ToArray()), default));
    }

    [Fact]
    public async Task ObjectTypeAndIdTravelTogether()
    {
        var service = new InAppNotificationService(new FakeStore(), new FakePublisher(), TimeProvider.System);
        var request = Request() with { ObjectId = null };
        await Assert.ThrowsAsync<AdminFault>(() => service.CreateAsync(Company, request, default));
    }

    [Fact]
    public void TopicIdsAreStablePerCode()
    {
        Assert.Equal(InAppTopics.TopicId(InAppTopics.EventPublished), InAppTopics.TopicId(InAppTopics.EventPublished));
        Assert.NotEqual(InAppTopics.TopicId(InAppTopics.EventPublished), InAppTopics.TopicId(InAppTopics.MembershipExpired));
    }

    private sealed class FakeStore : IInAppNotificationStore
    {
        public Task<InAppNotificationView?> GetAsync(Guid accountId, Guid id, CancellationToken ct) => Task.FromResult<InAppNotificationView?>(null);
        private readonly HashSet<Guid> events = [];
        public Task<(InAppNotificationResult Result, IReadOnlyList<CreatedInAppNotification> Created)> CreateAsync(
            string producer, InAppNotificationRequest request, DateTimeOffset now, CancellationToken ct)
        {
            if (!events.Add(request.EventId))
                return Task.FromResult<(InAppNotificationResult, IReadOnlyList<CreatedInAppNotification>)>((new(Guid.Empty, true, request.RecipientAccountIds.Count), []));
            var created = request.RecipientAccountIds.Select(account => new CreatedInAppNotification(account,
                new(Guid.NewGuid(), request.TopicCode, request.TenantId, request.Title, request.Body, request.ObjectType, request.ObjectId, now, null))).ToArray();
            return Task.FromResult<(InAppNotificationResult, IReadOnlyList<CreatedInAppNotification>)>((new(Guid.NewGuid(), false, created.Length), created));
        }
        public Task<InAppNotificationPage> ListAsync(Guid accountId, bool unreadOnly, int page, int pageSize, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> UnreadCountAsync(Guid accountId, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> MarkReadAsync(Guid accountId, Guid notificationId, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> MarkAllReadAsync(Guid accountId, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class FakePublisher : IInAppNotificationPublisher
    {
        public bool Fail { get; init; }
        public List<IReadOnlyList<CreatedInAppNotification>> Published { get; } = [];
        public Task PublishAsync(IReadOnlyList<CreatedInAppNotification> created, CancellationToken ct)
        {
            if (Fail) throw new InvalidOperationException("hub down");
            Published.Add(created);
            return Task.CompletedTask;
        }
    }
}
