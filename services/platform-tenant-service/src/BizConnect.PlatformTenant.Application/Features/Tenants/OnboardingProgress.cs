using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.Tenants;
/// <summary>Where the setup of an association stands. Computed for display from the dossier, the first package and the
/// activation; it is never stored and grants nothing: every command checks its own conditions.</summary>
public enum OnboardingStep
{
    AWAITING_DOCUMENTS,
    AWAITING_REVIEW,
    NEEDS_SUPPLEMENT,
    DOCUMENTS_REJECTED,
    AWAITING_PLAN,
    AWAITING_PAYMENT,
    ACTIVATING,
    ACTIVATION_DELAYED
}

/// <param name="Reason">What the platform wrote when it returned or rejected the dossier.</param>
/// <param name="PaidAt">When the first payment was verified; set only while the activation runs.</param>
public sealed record OnboardingProgress(OnboardingStep Step, string? Reason = null, DateTimeOffset? PaidAt = null);

/// <param name="Review">The latest dossier the association sent; a draft it is preparing does not hide the last answer.</param>
/// <param name="ActivationStartedAt">From the status history: the payment that moved the association to PROVISIONING.</param>
public sealed record OnboardingFacts(bool LegalApproved, AssociationVerificationStatus? Review, string? ReviewReason, bool HasUnpaidPackage, DateTimeOffset? ActivationStartedAt);

public static class OnboardingProgressRules
{
    /// <summary>Activation normally takes seconds. After this long it is shown as unfinished; the worker keeps trying.</summary>
    public static readonly TimeSpan ActivationDelay = TimeSpan.FromMinutes(5);

    /// <summary>Null once the association has been activated or its setup cancelled.</summary>
    public static OnboardingProgress? Of(TenantStatus status, OnboardingFacts? facts, DateTimeOffset now) => (status, facts) switch
    {
        (_, null) => null,
        (TenantStatus.PROVISIONING, _) => new(facts.ActivationStartedAt + ActivationDelay <= now ? OnboardingStep.ACTIVATION_DELAYED : OnboardingStep.ACTIVATING, PaidAt: facts.ActivationStartedAt),
        (TenantStatus.PENDING, { LegalApproved: true }) => new(facts.HasUnpaidPackage ? OnboardingStep.AWAITING_PAYMENT : OnboardingStep.AWAITING_PLAN),
        (TenantStatus.PENDING, _) => facts.Review switch
        {
            AssociationVerificationStatus.SUBMITTED => new(OnboardingStep.AWAITING_REVIEW),
            AssociationVerificationStatus.NEED_MORE_INFO => new(OnboardingStep.NEEDS_SUPPLEMENT, facts.ReviewReason),
            AssociationVerificationStatus.REJECTED => new(OnboardingStep.DOCUMENTS_REJECTED, facts.ReviewReason),
            _ => new(OnboardingStep.AWAITING_DOCUMENTS)
        },
        _ => null
    };
}
