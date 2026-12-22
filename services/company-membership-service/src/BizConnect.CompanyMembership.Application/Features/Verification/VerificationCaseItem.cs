using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification;
public sealed record VerificationCaseItem(Guid CaseId, Guid CompanyId, string CompanyDisplayName, string CompanyLegalName, VerificationCaseKind Kind, VerificationCaseStatus Status, VerificationSeverity? Severity, DateTimeOffset? DueAt, bool Overdue, DateTimeOffset? SubmittedAt, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<string> ProposedFields, DateTimeOffset? DecidedAt = null, bool SelfSubmitted = false);
