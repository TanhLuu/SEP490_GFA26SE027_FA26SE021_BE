using BizConnect.CommunityEvent.Application.Features.Insights;
using BizConnect.CommunityEvent.Application.Features.PublicLanding;
using BizConnect.CommunityEvent.Application.Features.Maintenance;
using BizConnect.CommunityEvent.Application.Features.Announcements;
using Microsoft.Extensions.DependencyInjection.Extensions;
using BizConnect.Persistence;
using BizConnect.Storage;
using BizConnect.Caching;
using BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
using BizConnect.Tenancy;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Infrastructure.External;
using BizConnect.CommunityEvent.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence;
public static class CommunityTenantCutover
{
    private static readonly string[] Messages = ["outbox_messages", "inbox_messages"];
    /// <summary>All Community tables are association data; integration messages belong through their payload tenant.</summary>
    public static TenantCutoverModel Model()
    {
        using var db = new CommunityEventDbContext(new DbContextOptionsBuilder<CommunityEventDbContext>().UseNpgsql().Options);
        var tables = db.Model.GetEntityTypes().Select(e => e.GetTableName()!).Distinct().Where(t => !Messages.Contains(t)).ToArray();
        return new(tables, [new("outbox_messages", "payload", $"status = '{BizConnect.CommunityEvent.Domain.Enums.OutboxStatus.PENDING}'"), new("inbox_messages", "payload")]);
    }
}
