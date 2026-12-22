using System.Text.Json.Serialization;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification;

/// <summary>Whether the association can operate once the decision is made.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StandingAfter
{
    /// <summary>Active before and after.</summary>
    UNCHANGED,
    /// <summary>Still being set up: it starts operating after its first package is paid.</summary>
    NOT_ACTIVATED,
    /// <summary>Active now, suspended by this decision.</summary>
    SUSPENDED,
    /// <summary>Suspended by this request, active again by this decision.</summary>
    RESTORED,
    /// <summary>Stays suspended until the documents of this request are approved.</summary>
    STILL_SUSPENDED,
    /// <summary>Stays suspended: only the Super Admin's restore action ends it.</summary>
    SUSPENDED_BY_ADMIN
}

/// <summary>What the association has to do after the decision.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum NextStep
{
    /// <summary>Nothing: approved.</summary>
    DONE,
    /// <summary>Verified: it can choose its first package and pay.</summary>
    CAN_PURCHASE,
    /// <summary>Nothing: closed.</summary>
    CLOSED,
    /// <summary>The first dossier is closed; the association can send another one.</summary>
    MAY_RESUBMIT,
    /// <summary>A new request for the same required documents opens at once (14 days).</summary>
    NEW_REQUEST,
    /// <summary>Closed, and the platform asks by itself for the required documents still missing (14 days).</summary>
    ASKED_AGAIN,
    /// <summary>Returned without a deadline (first dossier).</summary>
    RETURNED,
    /// <summary>Returned for 14 days; missing the deadline suspends the association.</summary>
    RETURNED_MANDATORY,
    /// <summary>Returned for 14 days; missing the deadline only closes it.</summary>
    RETURNED_OPTIONAL,
    /// <summary>Returned, but the platform is about to replace it by a request for missing required documents.</summary>
    RETURNED_REPLACED
}

/// <summary>What one decision does. The Super Admin confirms <see cref="Code"/>; when it is no longer true, nothing is done.</summary>
public sealed record AssociationVerificationConsequence(StandingAfter Standing, NextStep Next)
{
    public string Code => $"{Standing}/{Next}";
}

/// <summary>The consequence of each decision open on a dossier now; null when the decision cannot be made.</summary>
public sealed record AssociationVerificationConsequences(AssociationVerificationConsequence? Approve, AssociationVerificationConsequence? RequestMoreInfo, AssociationVerificationConsequence? Reject, AssociationVerificationConsequence? Cancel);

/// <summary>One document type shown to associations with what the association has sent for it. Read from the stored
/// dossiers; nothing here is a stored status.</summary>
/// <param name="ApprovedAt">When the current version was approved; it stays valid while a newer one is prepared or reviewed.</param>
/// <param name="ApprovedFiles">Files of the current version, from the latest approved dossier that holds the type.</param>
/// <param name="Progress">What the open dossier does with the type; null when it does not hold it.</param>
/// <param name="CanAdd">The administrator can upload a file of this type on their own now.</param>
public sealed record AssociationLegalDocumentItem(string Code, string Name, string? Description, bool Required, DateTimeOffset? ApprovedAt, IReadOnlyList<AssociationVerificationDocumentView> ApprovedFiles, DocumentProgress? Progress, bool CanAdd);

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DocumentProgress
{
    /// <summary>The platform asks for it and no file has been added.</summary>
    REQUESTED,
    /// <summary>A file has been added; the dossier is not sent yet.</summary>
    DRAFT,
    /// <summary>The platform returned the dossier for more information.</summary>
    NEEDS_MORE,
    /// <summary>Sent, waiting for the platform's decision.</summary>
    IN_REVIEW
}
