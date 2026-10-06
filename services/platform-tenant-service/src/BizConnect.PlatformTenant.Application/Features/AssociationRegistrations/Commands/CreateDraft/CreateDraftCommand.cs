using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.Commands.CreateDraft;

public sealed record CreateDraftCommand(
    CreateAssociationRegistrationRequest Request) : ICommand<AssociationRegistrationResponse>;
