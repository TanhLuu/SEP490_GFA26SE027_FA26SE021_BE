using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using MediatR;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Announcements;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentVerified;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentFailed;
using BizConnect.CommunityEvent.Application.Features.Maintenance;
using Microsoft.Extensions.Logging;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.PromoteEventWaitlist;
using Microsoft.Extensions.DependencyInjection;
using BizConnect.CommunityEvent.Application.Features.Maintenance.Commands.AdvanceEventLifecycle;

namespace BizConnect.CommunityEvent.Infrastructure.Messaging;
public sealed class ScopedCommunityMaintenanceRunner(IServiceScopeFactory scopes) : ICommunityMaintenanceRunner
{
    public async Task RunEventAsync(Guid tenant, Guid id, DateTimeOffset now, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISender>().Send(new AdvanceEventLifecycleCommand(tenant, id, now), ct);
    }
}
