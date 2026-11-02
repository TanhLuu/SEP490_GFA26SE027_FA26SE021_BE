using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification;
public static class CompanyVerificationRules
{
    public const int DefaultDueDays = 14, MaximumDocuments = 20;
    public static readonly VerificationCaseStatus[] Open = [VerificationCaseStatus.AWAITING_OWNER, VerificationCaseStatus.SUBMITTED, VerificationCaseStatus.UNDER_REVIEW];
    /// <summary>Cases the platform has to decide on (the owner has submitted them).</summary>
    public static readonly VerificationCaseStatus[] AwaitingReview = [VerificationCaseStatus.SUBMITTED, VerificationCaseStatus.UNDER_REVIEW];
    public static bool IsOpen(VerificationCaseStatus status) => Open.Contains(status);
    /// <summary>Profile keys a change request proposes, so a queue shows what the company asks to change.</summary>
    public static string[] ProposedFields(CompanyVerificationCase item) => new (string Key, bool Set)[]
    {
        ("legalName", item.ProposedLegalName is not null),
        ("taxId", item.ProposedTaxId is not null),
        ("displayName", item.ProposedDisplayName is not null),
        ("email", item.ProposedEmail is not null),
        ("phone", item.ProposedPhone is not null),
        ("address", item.ProposedAddress is not null),
        ("foundedDate", item.ProposedFoundedDate is not null)
    }.Where(x => x.Set).Select(x => x.Key).ToArray();
    public static bool Overdue(CompanyVerificationCase item, DateTimeOffset now) => item.Status == VerificationCaseStatus.AWAITING_OWNER && item.DueAt is { } due && due <= now;
    /// <summary>Legal identity values need a supporting document (business registration certificate).</summary>
    public static bool ChangesLegalIdentity(CompanyVerificationCase item) => item.ProposedLegalName is not null || item.ProposedTaxId is not null || item.ProposedFoundedDate is not null;
    public static bool Transition(VerificationCaseStatus from, VerificationCaseStatus to) => (from, to) switch
    {
        (VerificationCaseStatus.AWAITING_OWNER, VerificationCaseStatus.SUBMITTED) => true,
        (VerificationCaseStatus.SUBMITTED, VerificationCaseStatus.UNDER_REVIEW) => true,
        (VerificationCaseStatus.SUBMITTED or VerificationCaseStatus.UNDER_REVIEW, VerificationCaseStatus.AWAITING_OWNER or VerificationCaseStatus.APPROVED or VerificationCaseStatus.REJECTED) => true,
        (VerificationCaseStatus.AWAITING_OWNER or VerificationCaseStatus.SUBMITTED or VerificationCaseStatus.UNDER_REVIEW, VerificationCaseStatus.CANCELLED) => true,
        _ => false
    };
}
