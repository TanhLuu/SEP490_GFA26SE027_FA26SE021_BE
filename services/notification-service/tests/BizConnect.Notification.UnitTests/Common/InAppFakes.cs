using BizConnect.Notification.Application.Features.InAppNotifications;

namespace BizConnect.Notification.UnitTests.Common;

/// <summary>In-memory inbox: one producer event is stored once; each account sees only its own rows.</summary>
public sealed class FakeInAppNotificationStore : IInAppNotificationStore
{
    private readonly Dictionary<(string Producer, Guid EventId), InAppNotificationResult> _events = new();
    public List<(Guid AccountId, InAppNotificationView View)> Rows { get; } = [];
    public int CreateCalls { get; private set; }

    public InAppNotificationView Add(Guid accountId, DateTimeOffset createdAt, DateTimeOffset? readAt = null)
    {
        var view = TestData.View(Guid.NewGuid(), createdAt, readAt);
        Rows.Add((accountId, view));
        return view;
    }

    public Task<(InAppNotificationResult Result, IReadOnlyList<CreatedInAppNotification> Created)> CreateAsync(
        string producer, InAppNotificationRequest request, DateTimeOffset now, CancellationToken ct)
    {
        CreateCalls++;
        if (_events.TryGetValue((producer, request.EventId), out var existing))
            return Task.FromResult<(InAppNotificationResult, IReadOnlyList<CreatedInAppNotification>)>((existing with { Duplicate = true }, []));
        var created = request.RecipientAccountIds.Select(account => new CreatedInAppNotification(account, new InAppNotificationView(
            Guid.NewGuid(), request.TopicCode, request.TenantId, request.Title, request.Body, request.ObjectType, request.ObjectId, now, null))).ToArray();
        Rows.AddRange(created.Select(c => (c.AccountId, c.View)));
        var result = new InAppNotificationResult(Guid.NewGuid(), false, created.Length);
        _events[(producer, request.EventId)] = result;
        return Task.FromResult<(InAppNotificationResult, IReadOnlyList<CreatedInAppNotification>)>((result, created));
    }

    public Task<InAppNotificationPage> ListAsync(Guid accountId, bool unreadOnly, int page, int pageSize, CancellationToken ct)
    {
        var mine = Rows.Where(r => r.AccountId == accountId).Select(r => r.View).ToArray();
        var shown = mine.Where(v => !unreadOnly || v.ReadAt is null).OrderByDescending(v => v.CreatedAt).ToArray();
        return Task.FromResult(new InAppNotificationPage(shown.Skip((page - 1) * pageSize).Take(pageSize).ToArray(), page, pageSize,
            shown.Length, mine.Count(v => v.ReadAt is null)));
    }

    public Task<int> UnreadCountAsync(Guid accountId, CancellationToken ct) =>
        Task.FromResult(Rows.Count(r => r.AccountId == accountId && r.View.ReadAt is null));

    public Task<InAppNotificationView?> GetAsync(Guid accountId, Guid id, CancellationToken ct) =>
        Task.FromResult(Rows.Where(r => r.AccountId == accountId && r.View.NotificationId == id).Select(r => r.View).FirstOrDefault());

    public Task<bool> MarkReadAsync(Guid accountId, Guid notificationId, DateTimeOffset now, CancellationToken ct)
    {
        var index = Rows.FindIndex(r => r.AccountId == accountId && r.View.NotificationId == notificationId);
        if (index < 0) return Task.FromResult(false);
        if (Rows[index].View.ReadAt is null) Rows[index] = (accountId, Rows[index].View with { ReadAt = now });
        return Task.FromResult(true);
    }

    public Task<int> MarkAllReadAsync(Guid accountId, DateTimeOffset now, CancellationToken ct)
    {
        var count = 0;
        for (var i = 0; i < Rows.Count; i++)
            if (Rows[i].AccountId == accountId && Rows[i].View.ReadAt is null) { Rows[i] = (accountId, Rows[i].View with { ReadAt = now }); count++; }
        return Task.FromResult(count);
    }

    public Task<int> DeleteAllAsync(Guid accountId, DateTimeOffset before, CancellationToken ct) =>
        Task.FromResult(Rows.RemoveAll(x => x.AccountId == accountId && x.View.CreatedAt <= before));
}

/// <summary>Records realtime fan-out; can be told to fail.</summary>
public sealed class FakeInAppPublisher : IInAppNotificationPublisher
{
    public Task InboxChangedAsync(Guid accountId, CancellationToken ct) => Task.CompletedTask;
    public int PublishCalls { get; private set; }
    public List<CreatedInAppNotification> Published { get; } = [];
    public Exception? Failure { get; set; }

    public Task PublishAsync(IReadOnlyList<CreatedInAppNotification> created, CancellationToken ct)
    {
        PublishCalls++;
        if (Failure is not null) throw Failure;
        Published.AddRange(created);
        return Task.CompletedTask;
    }
}
