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
    /// <summary>The request was brought back to its group: a type left it, it closed, or its suspension ended.</summary>
    Withdrawn
}
