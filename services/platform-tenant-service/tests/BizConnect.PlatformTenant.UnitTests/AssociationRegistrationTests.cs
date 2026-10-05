using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

public sealed class AssociationRegistrationTests
{
    private static readonly Guid ApplicantId = Guid.NewGuid();
    private static readonly Guid AdminId = Guid.NewGuid();
    private static readonly DateTimeOffset Now =
        new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CreateDraft_WithValidData_CreatesDraftAndInitialHistory()
    {
        var registration = CreateDraft();

        Assert.Equal(AssociationRegistrationStatus.DRAFT, registration.Status);
        Assert.Equal(1, registration.Version);
        Assert.Null(registration.ApprovedTenantId);
        var history = Assert.Single(registration.History);
        Assert.Null(history.FromStatus);
        Assert.Equal(AssociationRegistrationStatus.DRAFT, history.ToStatus);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void CreateDraft_WithInvalidLegalName_Throws(string? legalName)
    {
        Assert.Throws<DomainValidationException>(() => CreateDraft(legalName: legalName));
    }

    [Fact]
    public void Submit_WithPlan_TransitionsAndAppendsHistory()
    {
        var registration = CreateDraft(Guid.NewGuid());

        registration.Submit(ApplicantId, Now.AddMinutes(1));

        Assert.Equal(AssociationRegistrationStatus.SUBMITTED, registration.Status);
        Assert.Equal(Now.AddMinutes(1), registration.SubmittedAt);
        Assert.Equal(2, registration.History.Count);
    }

    [Fact]
    public void Submit_WithoutPlan_Throws()
    {
        var registration = CreateDraft();

        Assert.Throws<DomainValidationException>(() =>
            registration.Submit(ApplicantId, Now.AddMinutes(1)));
    }

    [Theory]
    [InlineData(AssociationRegistrationStatus.DRAFT)]
    [InlineData(AssociationRegistrationStatus.SUBMITTED)]
    [InlineData(AssociationRegistrationStatus.UNDER_REVIEW)]
    [InlineData(AssociationRegistrationStatus.NEED_MORE_INFO)]
    public void Withdraw_FromAllowedState_TransitionsToWithdrawn(
        AssociationRegistrationStatus startingStatus)
    {
        var registration = MoveTo(startingStatus);

        registration.Withdraw(ApplicantId, "No longer needed", Now.AddHours(1));

        Assert.Equal(AssociationRegistrationStatus.WITHDRAWN, registration.Status);
        Assert.Equal(
            AssociationRegistrationStatus.WITHDRAWN,
            registration.History.Last().ToStatus);
    }

    [Fact]
    public void StartReview_FromSubmitted_SetsReviewerAndHistory()
    {
        var registration = MoveTo(AssociationRegistrationStatus.SUBMITTED);

        registration.StartReview(AdminId, Now.AddMinutes(2));

        Assert.Equal(AssociationRegistrationStatus.UNDER_REVIEW, registration.Status);
        Assert.Equal(AdminId, registration.ReviewedByAccountId);
        Assert.Equal(Now.AddMinutes(2), registration.ReviewedAt);
    }

    [Fact]
    public void RequestInformation_CreatesOpenRequestAndTransitions()
    {
        var registration = MoveTo(AssociationRegistrationStatus.UNDER_REVIEW);

        var request = registration.RequestInformation(
            AdminId,
            "Please provide another certificate.",
            Now.AddMinutes(3));

        Assert.Equal(InformationRequestStatus.OPEN, request.Status);
        Assert.Equal(AssociationRegistrationStatus.NEED_MORE_INFO, registration.Status);
        Assert.Equal(
            AssociationRegistrationStatus.NEED_MORE_INFO,
            registration.History.Last().ToStatus);
    }

    [Fact]
    public void RespondToInformationRequest_RespondsAndReturnsToSubmitted()
    {
        var registration = MoveTo(AssociationRegistrationStatus.UNDER_REVIEW);
        var request = registration.RequestInformation(
            AdminId,
            "Please clarify.",
            Now.AddMinutes(3));

        registration.RespondToInformationRequest(
            request.InformationRequestId,
            "Clarification supplied.",
            ApplicantId,
            Now.AddMinutes(4));

        Assert.Equal(InformationRequestStatus.RESPONDED, request.Status);
        Assert.Equal("Clarification supplied.", request.ResponseMessage);
        Assert.Equal(AssociationRegistrationStatus.SUBMITTED, registration.Status);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Reject_WithoutReason_Throws(string? reason)
    {
        var registration = MoveTo(AssociationRegistrationStatus.UNDER_REVIEW);

        Assert.Throws<DomainValidationException>(() =>
            registration.Reject(AdminId, reason, Now.AddMinutes(3)));
    }

    [Fact]
    public void Reject_FromUnderReview_IsTerminalForEditing()
    {
        var registration = MoveTo(AssociationRegistrationStatus.UNDER_REVIEW);
        registration.Reject(AdminId, "Eligibility requirements were not met.", Now.AddMinutes(3));

        Assert.Equal(AssociationRegistrationStatus.REJECTED, registration.Status);
        Assert.Throws<DomainValidationException>(() => registration.UpdateDetails(
            "Changed",
            null,
            "contact@example.com",
            null,
            null,
            "Representative",
            "representative@example.com",
            Guid.NewGuid(),
            Now.AddMinutes(4)));
    }

    [Fact]
    public void InvalidTransition_IsRejectedWithoutAppendingHistory()
    {
        var registration = CreateDraft(Guid.NewGuid());
        var historyCount = registration.History.Count;

        Assert.Throws<DomainValidationException>(() =>
            registration.StartReview(AdminId, Now.AddMinutes(1)));
        Assert.Equal(historyCount, registration.History.Count);
    }

    [Fact]
    public void Approve_FromUnderReview_AssignsTenantReviewerAndHistory()
    {
        var registration = MoveTo(AssociationRegistrationStatus.UNDER_REVIEW);
        var tenantId = Guid.NewGuid();

        registration.Approve(tenantId, AdminId, Now.AddMinutes(3));

        Assert.Equal(AssociationRegistrationStatus.APPROVED, registration.Status);
        Assert.Equal(tenantId, registration.ApprovedTenantId);
        Assert.Equal(AdminId, registration.ReviewedByAccountId);
        Assert.Equal(
            AssociationRegistrationStatus.APPROVED,
            registration.History.Last().ToStatus);
    }

    [Theory]
    [InlineData(AssociationRegistrationStatus.DRAFT)]
    [InlineData(AssociationRegistrationStatus.SUBMITTED)]
    [InlineData(AssociationRegistrationStatus.NEED_MORE_INFO)]
    [InlineData(AssociationRegistrationStatus.REJECTED)]
    [InlineData(AssociationRegistrationStatus.WITHDRAWN)]
    public void Approve_FromInvalidState_Throws(AssociationRegistrationStatus status)
    {
        var registration = MoveTo(status);

        Assert.Throws<DomainValidationException>(() =>
            registration.Approve(Guid.NewGuid(), AdminId, Now.AddHours(2)));
    }

    private static AssociationRegistration MoveTo(AssociationRegistrationStatus status)
    {
        var registration = CreateDraft(Guid.NewGuid());
        if (status == AssociationRegistrationStatus.DRAFT)
        {
            return registration;
        }

        registration.Submit(ApplicantId, Now.AddMinutes(1));
        if (status == AssociationRegistrationStatus.SUBMITTED)
        {
            return registration;
        }

        registration.StartReview(AdminId, Now.AddMinutes(2));
        if (status == AssociationRegistrationStatus.UNDER_REVIEW)
        {
            return registration;
        }

        registration.RequestInformation(AdminId, "More information", Now.AddMinutes(3));
        if (status == AssociationRegistrationStatus.NEED_MORE_INFO)
        {
            return registration;
        }

        if (status == AssociationRegistrationStatus.REJECTED)
        {
            registration.RespondToInformationRequest(
                registration.InformationRequests.Single().InformationRequestId,
                "Response",
                ApplicantId,
                Now.AddMinutes(4));
            registration.StartReview(AdminId, Now.AddMinutes(5));
            registration.Reject(AdminId, "Rejected", Now.AddMinutes(6));
            return registration;
        }

        registration.Withdraw(ApplicantId, "Withdrawn", Now.AddMinutes(4));
        return registration;
    }

    private static AssociationRegistration CreateDraft(
        Guid? planVersionId = null,
        string? legalName = "Example Association") =>
        AssociationRegistration.CreateDraft(
            ApplicantId,
            legalName,
            "EXAMPLE",
            "contact@example.com",
            "+84 900 000 000",
            "Ho Chi Minh City",
            "Nguyen Van A",
            "representative@example.com",
            planVersionId,
            Now);
}
