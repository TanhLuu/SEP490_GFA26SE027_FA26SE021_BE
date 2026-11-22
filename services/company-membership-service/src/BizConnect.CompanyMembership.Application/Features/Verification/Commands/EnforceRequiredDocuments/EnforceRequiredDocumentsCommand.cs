using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.EnforceRequiredDocuments;
// System: run by the enforcement worker, never by a person.
public sealed record EnforceRequiredDocumentsCommand : IRequest<RequiredDocumentsEnforcement>;

/// <summary>
/// What one enforcement pass did: requests opened or extended for missing documents, companies suspended as overdue,
/// and requests that shrank or closed because a type is no longer required.
/// </summary>
public sealed record RequiredDocumentsEnforcement(int Requested, int Suspended, int Withdrawn = 0);
