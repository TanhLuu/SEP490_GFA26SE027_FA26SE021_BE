using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.Commands.DeleteDocument;

public sealed record DeleteDocumentCommand(
    Guid RegistrationId,
    Guid DocumentId) : ICommand<Unit>;
