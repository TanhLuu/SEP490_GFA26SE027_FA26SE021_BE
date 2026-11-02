using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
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

namespace BizConnect.CommunityEvent.Application.Features.Events.Queries.GetCommittedRegistration;
public sealed record GetCommittedRegistrationQuery(Guid TenantId, EventRegistrationDto Registration) : IRequest<EventRegistrationDto>, IInternalCommunityRequest;
