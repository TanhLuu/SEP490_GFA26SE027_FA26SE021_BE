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

namespace BizConnect.CommunityEvent.Application.Features.Maintenance.Commands.CloseExpiredSurveys;
public sealed class CloseExpiredSurveysCommandHandler(ICommunityMaintenanceStore maintenance, TimeProvider clock) : IRequestHandler<CloseExpiredSurveysCommand, int>
{
    public Task<int> Handle(CloseExpiredSurveysCommand command, CancellationToken ct) => maintenance.SetSurveyStatusesBeforeAsync(SurveyStatus.OPEN, SurveyStatus.CLOSED, clock.GetUtcNow(), ct);
}
