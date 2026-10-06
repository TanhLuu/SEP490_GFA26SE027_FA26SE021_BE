using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.Commands.AddDocument;

public sealed record AddDocumentCommand(
    Guid RegistrationId,
    AddAssociationRegistrationDocumentRequest Request) : ICommand<AssociationRegistrationDocumentResponse>;
