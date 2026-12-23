using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Maintenance;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Domain.Enums;
namespace BizConnect.CommunityEvent.UnitTests.Common;
/// <summary>The association is active and its package includes everything.</summary>
internal sealed class ActiveAssociation : ICommunityPackagePolicy
{
    public Task RequireAsync(Guid tenant, string code, CancellationToken ct) => Task.CompletedTask;
    public Task RequireOperationalAsync(Guid tenant, CancellationToken ct) => Task.CompletedTask;
    public Task<string> TenantStatusAsync(Guid tenant, CancellationToken ct) => Task.FromResult("ACTIVE");
}
internal sealed class MaintenanceStore : ICommunityMaintenanceStore, ICommunityMaintenanceRunner
{
    public List<CommunityObjectRef> DueVoting { get; } = [];
    public List<CommunityObjectRef> DueEvents { get; } = [];
    public List<Survey> Surveys { get; } = [];
    public List<Guid> Run { get; } = [];
    public Guid? FailedEvent { get; set; }
    public Task<IReadOnlyList<CommunityObjectRef>> DueVotingAsync(DateTimeOffset now, CancellationToken ct) => Task.FromResult<IReadOnlyList<CommunityObjectRef>>(DueVoting.ToArray());
    public Task<IReadOnlyList<CommunityObjectRef>> StartedVotingAsync(DateTimeOffset now, CancellationToken ct) => Task.FromResult<IReadOnlyList<CommunityObjectRef>>([]);
    public Task<IReadOnlyList<CommunityObjectRef>> DueEventsAsync(DateTimeOffset now, CancellationToken ct) => Task.FromResult<IReadOnlyList<CommunityObjectRef>>(DueEvents.ToArray());
    public Task<int> SetSurveyStatusesBeforeAsync(SurveyStatus expected, SurveyStatus target, DateTimeOffset cutoff, CancellationToken ct) { var rows = Surveys.Where(s => s.Status == expected && s.ClosesAt <= cutoff).ToArray(); foreach (var s in rows) s.Status = target; return Task.FromResult(rows.Length); }
    public List<CommunityReminder> DueReminders { get; } = [];
    public Guid[] Registrants { get; set; } = [];
    public List<(CommunityReminder Reminder, BizConnect.CommunityEvent.Domain.Integration.OutboxMessage? Notice)> Reminded { get; } = [];
    public Task<IReadOnlyList<CommunityReminder>> DueRemindersAsync(DateTimeOffset now, CancellationToken ct) => Task.FromResult<IReadOnlyList<CommunityReminder>>(DueReminders.Where(r => Reminded.All(x => x.Reminder != r)).ToArray());
    public Task<Guid[]> EventRegistrantAccountsAsync(Guid eventId, CancellationToken ct) => Task.FromResult(Registrants);
    public Task<bool> RecordReminderAsync(CommunityReminder reminder, BizConnect.CommunityEvent.Domain.Integration.OutboxMessage? notice, DateTimeOffset now, CancellationToken ct) { Reminded.Add((reminder, notice)); return Task.FromResult(true); }
    public Task RunEventAsync(Guid tenant, Guid id, DateTimeOffset now, CancellationToken ct) { Run.Add(id); return id == FailedEvent ? Task.FromException(new ExternalDependencyUnavailableException()) : Task.CompletedTask; }
}
