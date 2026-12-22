namespace BizConnect.CompanyMembership.Application.Features.Verification;

/// <summary>Whether the company can operate once the decision is made.</summary>
public enum StandingAfter
{
    /// <summary>Active before and after.</summary>
    UNCHANGED,
    /// <summary>Active now, suspended by this decision.</summary>
    SUSPENDED,
    /// <summary>Suspended by this request, active again by this decision.</summary>
    RESTORED,
    /// <summary>Stays suspended until the documents of this request are approved.</summary>
    STILL_SUSPENDED,
    /// <summary>Stays suspended: only the Super Admin's restore action ends it.</summary>
    SUSPENDED_BY_ADMIN,
    /// <summary>Stays suspended until another request is approved.</summary>
    SUSPENDED_BY_REQUEST
}

/// <summary>What the owner has to do after the decision.</summary>
public enum NextStep
{
    /// <summary>Nothing: approved.</summary>
    DONE,
    /// <summary>Nothing: closed.</summary>
    CLOSED,
    /// <summary>A new request for the same mandatory documents opens at once (14 days).</summary>
    NEW_REQUEST,
    /// <summary>Closed, and the platform asks by itself for the mandatory documents still missing (14 days).</summary>
    ASKED_AGAIN,
    /// <summary>Returned to the owner, without a deadline (change request).</summary>
    RETURNED,
    /// <summary>Returned for 14 days; missing the deadline suspends the company.</summary>
    RETURNED_MANDATORY,
    /// <summary>Returned for 14 days; missing the deadline only closes it.</summary>
    RETURNED_OPTIONAL,
    /// <summary>Returned, but the platform is about to replace it by a request for missing mandatory documents.</summary>
    RETURNED_REPLACED
}

/// <summary>What one decision does. The Super Admin confirms <see cref="Code"/>; when it is no longer true, nothing is done.</summary>
public sealed record VerificationConsequence(StandingAfter Standing, NextStep Next)
{
    public string Code => $"{Standing}/{Next}";
}

/// <summary>The consequence of each decision open on a case now; null when the decision cannot be made.</summary>
/// <param name="RequestMoreInfo">Returning the case with the documents it asks for now.</param>
/// <param name="RequestMoreInfoMandatory">Returning it with mandatory documents chosen by the Super Admin.</param>
/// <param name="RequestMoreInfoOptional">Returning it with optional documents chosen by the Super Admin.</param>
public sealed record VerificationConsequences(VerificationConsequence? Approve, VerificationConsequence? RequestMoreInfo, VerificationConsequence? RequestMoreInfoMandatory, VerificationConsequence? RequestMoreInfoOptional, VerificationConsequence? Reject, VerificationConsequence? Withdraw);
