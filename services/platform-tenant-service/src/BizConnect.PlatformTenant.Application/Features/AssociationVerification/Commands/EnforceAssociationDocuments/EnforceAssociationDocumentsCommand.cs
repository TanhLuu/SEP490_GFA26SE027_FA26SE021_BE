using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.EnforceAssociationDocuments;
// System: run by the enforcement worker for one association, never by a person.
public sealed record EnforceAssociationDocumentsCommand(Guid TenantId) : IRequest<AssociationDocumentEnforcement>;

/// <summary>What the check did for the association.</summary>
public enum AssociationDocumentEnforcement
{
    None,
    Requested,
    Suspended,
    /// <summary>A type no longer required left the platform request; with none left it closed.</summary>
    Withdrawn
}
