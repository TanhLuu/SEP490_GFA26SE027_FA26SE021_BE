using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Rules;
public static class CompanyVerificationRules
{
    /// <summary>Every document request gives 14 days. One request, and one side of the catalog, holds at most ten mandatory types.</summary>
    public const int DefaultDueDays = 14, MaximumDocuments = 20, MaximumRequestedTypes = 10;
    /// <summary>The platform is late once a submission has waited longer than this. A warning only: nothing is decided by it.</summary>
    public const int ReviewDays = 7;
    public static readonly VerificationCaseStatus[] Open = [VerificationCaseStatus.AWAITING_OWNER, VerificationCaseStatus.SUBMITTED];
    /// <summary>Cases the platform has to decide on (the owner has submitted them).</summary>
    public static readonly VerificationCaseStatus[] AwaitingReview = [VerificationCaseStatus.SUBMITTED];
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
        (VerificationCaseStatus.SUBMITTED, VerificationCaseStatus.AWAITING_OWNER or VerificationCaseStatus.APPROVED or VerificationCaseStatus.REJECTED) => true,
        (VerificationCaseStatus.AWAITING_OWNER or VerificationCaseStatus.SUBMITTED, VerificationCaseStatus.CANCELLED) => true,
        _ => false
    };
}
