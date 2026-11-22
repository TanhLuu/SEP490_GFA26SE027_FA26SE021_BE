using BizConnect.InsightsAudit.Application.Abstractions.Messaging;
using BizConnect.InsightsAudit.Domain.Entities;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RunEngagementNarrativeJob;

/// <summary>Runs one job the worker has leased with LeaseToken. Every outcome is written to the job, never thrown.</summary>
public sealed record RunEngagementNarrativeJobCommand(EngagementNarrativeJob Job, Guid LeaseToken) : ICommand<Unit>;
