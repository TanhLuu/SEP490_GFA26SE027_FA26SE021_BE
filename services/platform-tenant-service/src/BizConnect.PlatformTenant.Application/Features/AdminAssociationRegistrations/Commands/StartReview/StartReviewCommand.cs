using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminAssociationRegistrations.Commands.StartReview;

public sealed record StartReviewCommand(
    Guid RegistrationId) : ICommand<AssociationRegistrationResponse>;
