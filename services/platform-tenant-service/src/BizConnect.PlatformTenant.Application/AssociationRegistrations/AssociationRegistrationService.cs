using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.AssociationRegistrations;

public sealed class AssociationRegistrationService(
    IAssociationRegistrationRepository repository,
    IIamAccountService iamAccountService,
    ICurrentAccount currentAccount,
    TimeProvider timeProvider) : IAssociationRegistrationService
{
    public async Task<AssociationRegistrationResponse> CreateDraftAsync(
        CreateAssociationRegistrationRequest request,
        CancellationToken cancellationToken)
    {
        if (!currentAccount.IsSuperAdmin) throw new ForbiddenException("Only Super Admin may create an association.");
        var accountId = GetCurrentAccountId();
        await EnsureEligibleAccountAsync(accountId, cancellationToken);
        await EnsurePlanVersionExistsWhenSelectedAsync(
            request.RequestedPlanVersionId,
            cancellationToken);
        var registration = AssociationRegistration.CreateDraft(
            accountId,
            request.LegalName,
            request.ShortName,
            request.ContactEmail,
            request.ContactPhone,
            request.AddressText,
            request.RepresentativeName,
            request.RepresentativeEmail,
            request.RequestedPlanVersionId,
            timeProvider.GetUtcNow());
        await repository.AddAsync(registration, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return await ReloadOwnedAsync(registration.AssociationRegistrationId, accountId, cancellationToken);
    }

    public async Task<IReadOnlyList<AssociationRegistrationListItemResponse>> GetMineAsync(
        CancellationToken cancellationToken)
    {
        var registrations = await repository.GetMineAsync(
            GetCurrentAccountId(),
            cancellationToken);
        return registrations.Select(MapListItem).ToArray();
    }

    public async Task<AssociationRegistrationResponse> GetMineByIdAsync(
        Guid registrationId,
        CancellationToken cancellationToken) =>
        Map(await repository.GetOwnedDetailsAsync(
            registrationId,
            GetCurrentAccountId(),
            cancellationToken)
            ?? throw RegistrationNotFound(registrationId));

    public async Task<AssociationRegistrationResponse> UpdateAsync(
        Guid registrationId,
        UpdateAssociationRegistrationRequest request,
        CancellationToken cancellationToken)
    {
        var accountId = GetCurrentAccountId();
        var registration = await GetOwnedForUpdateAsync(
            registrationId,
            accountId,
            cancellationToken);
        EnsureState(
            registration,
            "edit registration details",
            AssociationRegistrationStatus.DRAFT,
            AssociationRegistrationStatus.NEED_MORE_INFO);
        await EnsurePlanVersionExistsWhenSelectedAsync(
            request.RequestedPlanVersionId,
            cancellationToken);
        registration.UpdateDetails(
            request.LegalName,
            request.ShortName,
            request.ContactEmail,
            request.ContactPhone,
            request.AddressText,
            request.RepresentativeName,
            request.RepresentativeEmail,
            request.RequestedPlanVersionId,
            timeProvider.GetUtcNow());
        await repository.SaveChangesAsync(cancellationToken);
        return await ReloadOwnedAsync(registrationId, accountId, cancellationToken);
    }

    public async Task<AssociationRegistrationResponse> SubmitAsync(
        Guid registrationId,
        CancellationToken cancellationToken)
    {
        if (!currentAccount.IsSuperAdmin) throw new ForbiddenException("Only Super Admin may submit an association registration.");
        var accountId = GetCurrentAccountId();
        var registration = await GetOwnedForUpdateAsync(
            registrationId,
            accountId,
            cancellationToken);
        EnsureState(registration, "submit", AssociationRegistrationStatus.DRAFT);
        if (!registration.RequestedPlanVersionId.HasValue)
        {
            throw new ApplicationValidationException(
                "RequestedPlanVersionId is required before submission.");
        }

        await EnsureEligibleAccountAsync(accountId, cancellationToken);
        await EnsurePlanVersionSelectableAsync(
            registration.RequestedPlanVersionId.Value,
            cancellationToken);
        registration.Submit(accountId, timeProvider.GetUtcNow());
        await repository.SaveChangesAsync(cancellationToken);
        return await ReloadOwnedAsync(registrationId, accountId, cancellationToken);
    }

    public async Task<AssociationRegistrationResponse> WithdrawAsync(
        Guid registrationId,
        WithdrawAssociationRegistrationRequest request,
        CancellationToken cancellationToken)
    {
        var accountId = GetCurrentAccountId();
        var registration = await GetOwnedForUpdateAsync(
            registrationId,
            accountId,
            cancellationToken);
        EnsureState(
            registration,
            "withdraw",
            AssociationRegistrationStatus.DRAFT,
            AssociationRegistrationStatus.SUBMITTED,
            AssociationRegistrationStatus.UNDER_REVIEW,
            AssociationRegistrationStatus.NEED_MORE_INFO);
        registration.Withdraw(accountId, request.Reason, timeProvider.GetUtcNow());
        await repository.SaveChangesAsync(cancellationToken);
        return await ReloadOwnedAsync(registrationId, accountId, cancellationToken);
    }

    public async Task<AssociationRegistrationDocumentResponse> AddDocumentAsync(
        Guid registrationId,
        AddAssociationRegistrationDocumentRequest request,
        CancellationToken cancellationToken)
    {
        var accountId = GetCurrentAccountId();
        var registration = await GetOwnedForUpdateAsync(
            registrationId,
            accountId,
            cancellationToken);
        EnsureState(
            registration,
            "add a document",
            AssociationRegistrationStatus.DRAFT,
            AssociationRegistrationStatus.NEED_MORE_INFO);
        var document = registration.AddDocument(
            request.DocumentType,
            request.FileName,
            request.ObjectKey,
            request.MimeType,
            request.Checksum,
            accountId,
            timeProvider.GetUtcNow());
        await repository.SaveChangesAsync(cancellationToken);
        return MapDocument(document);
    }

    public async Task DeleteDocumentAsync(
        Guid registrationId,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        var accountId = GetCurrentAccountId();
        var registration = await GetOwnedForUpdateAsync(
            registrationId,
            accountId,
            cancellationToken);
        EnsureState(
            registration,
            "delete a document",
            AssociationRegistrationStatus.DRAFT);
        var document = registration.Documents.SingleOrDefault(item =>
            item.AssociationRegistrationDocumentId == documentId)
            ?? throw new NotFoundException($"Document '{documentId}' was not found.");
        registration.RemoveDraftDocument(documentId, timeProvider.GetUtcNow());
        repository.RemoveDocument(document);
        await repository.SaveChangesAsync(cancellationToken);
    }

    public async Task<AssociationRegistrationResponse> RespondToInformationRequestAsync(
        Guid registrationId,
        Guid informationRequestId,
        RespondRegistrationInformationRequest request,
        CancellationToken cancellationToken)
    {
        EnsureRequiredMessage(request.Message, "Message");
        var accountId = GetCurrentAccountId();
        var registration = await GetOwnedForUpdateAsync(
            registrationId,
            accountId,
            cancellationToken);
        EnsureState(
            registration,
            "respond to an information request",
            AssociationRegistrationStatus.NEED_MORE_INFO);
        var informationRequest = registration.InformationRequests.SingleOrDefault(item =>
            item.InformationRequestId == informationRequestId)
            ?? throw new NotFoundException(
                $"Information request '{informationRequestId}' was not found.");
        if (informationRequest.Status != InformationRequestStatus.OPEN)
        {
            throw new ConflictException("Only an OPEN information request can be responded to.");
        }

        registration.RespondToInformationRequest(
            informationRequestId,
            request.Message,
            accountId,
            timeProvider.GetUtcNow());
        await repository.SaveChangesAsync(cancellationToken);
        return await ReloadOwnedAsync(registrationId, accountId, cancellationToken);
    }

    public async Task<PagedResponse<AssociationRegistrationListItemResponse>> GetAdminPageAsync(
        AssociationRegistrationStatus? status,
        DateTimeOffset? submittedFrom,
        DateTimeOffset? submittedTo,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        if (status.HasValue && !Enum.IsDefined(status.Value))
        {
            throw new ApplicationValidationException("Status has an unsupported value.");
        }

        if (page < 1 || pageSize is < 1 or > 100)
        {
            throw new ApplicationValidationException(
                "Page must be at least 1 and pageSize must be between 1 and 100.");
        }

        if (submittedFrom.HasValue
            && submittedTo.HasValue
            && submittedFrom.Value > submittedTo.Value)
        {
            throw new ApplicationValidationException(
                "submittedFrom must not be later than submittedTo.");
        }

        var result = await repository.GetPageAsync(
            status,
            submittedFrom?.ToUniversalTime(),
            submittedTo?.ToUniversalTime(),
            page,
            pageSize,
            cancellationToken);
        return new PagedResponse<AssociationRegistrationListItemResponse>(
            result.Items.Select(MapListItem).ToArray(),
            page,
            pageSize,
            result.TotalCount,
            (int)Math.Ceiling(result.TotalCount / (double)pageSize));
    }

    public async Task<AssociationRegistrationResponse> GetAdminByIdAsync(
        Guid registrationId,
        CancellationToken cancellationToken) =>
        Map(await repository.GetDetailsAsync(registrationId, cancellationToken)
            ?? throw RegistrationNotFound(registrationId));

    public async Task<AssociationRegistrationResponse> StartReviewAsync(
        Guid registrationId,
        CancellationToken cancellationToken)
    {
        var adminId = GetCurrentAccountId();
        var registration = await GetForUpdateAsync(registrationId, cancellationToken);
        EnsureState(
            registration,
            "start review",
            AssociationRegistrationStatus.SUBMITTED);
        registration.StartReview(adminId, timeProvider.GetUtcNow());
        await repository.SaveChangesAsync(cancellationToken);
        return await ReloadAdminAsync(registrationId, cancellationToken);
    }

    public async Task<AssociationRegistrationResponse> RequestInformationAsync(
        Guid registrationId,
        RequestRegistrationInformationRequest request,
        CancellationToken cancellationToken)
    {
        EnsureRequiredMessage(request.Message, "Message");
        var adminId = GetCurrentAccountId();
        var registration = await GetForUpdateAsync(registrationId, cancellationToken);
        EnsureState(
            registration,
            "request more information",
            AssociationRegistrationStatus.UNDER_REVIEW);
        if (registration.InformationRequests.Any(item => item.Status == InformationRequestStatus.OPEN))
        {
            throw new ConflictException(
                "A registration can have at most one OPEN information request.");
        }

        registration.RequestInformation(adminId, request.Message, timeProvider.GetUtcNow());
        await repository.SaveChangesAsync(cancellationToken);
        return await ReloadAdminAsync(registrationId, cancellationToken);
    }

    public async Task<AssociationRegistrationResponse> RejectAsync(
        Guid registrationId,
        RejectAssociationRegistrationRequest request,
        CancellationToken cancellationToken)
    {
        EnsureRequiredMessage(request.Reason, "Reason");
        var adminId = GetCurrentAccountId();
        var registration = await GetForUpdateAsync(registrationId, cancellationToken);
        EnsureState(registration, "reject", AssociationRegistrationStatus.UNDER_REVIEW);
        registration.Reject(adminId, request.Reason, timeProvider.GetUtcNow());
        await repository.SaveChangesAsync(cancellationToken);
        return await ReloadAdminAsync(registrationId, cancellationToken);
    }

    private async Task EnsureEligibleAccountAsync(
        Guid accountId,
        CancellationToken cancellationToken)
    {
        IamAccountStatusResult account;
        try
        {
            account = await iamAccountService.GetAccountStatusAsync(accountId, cancellationToken);
        }
        catch (ServiceUnavailableException exception)
        {
            // Do not expose dependency diagnostics through the public ProblemDetails response.
            throw new ServiceUnavailableException("IAM account verification is unavailable.", exception);
        }

        if (!account.VerificationAvailable)
        {
            throw new ServiceUnavailableException("IAM account verification is unavailable.");
        }

        if (account.AccountId != accountId)
        {
            throw new ForbiddenException("IAM account verification does not match the authenticated identity.");
        }

        if (!account.Exists)
        {
            throw new ForbiddenException("The authenticated IAM account no longer exists.");
        }

        if (!account.IsActive || !account.IsUsable)
        {
            throw new ForbiddenException("The authenticated IAM account is not active or usable.");
        }

        if (!account.IsVerified)
        {
            throw new ForbiddenException(
                "The authenticated IAM account has not completed required verification.");
        }
    }

    private async Task EnsurePlanVersionExistsWhenSelectedAsync(
        Guid? planVersionId,
        CancellationToken cancellationToken)
    {
        if (planVersionId.HasValue)
        {
            _ = await GetPlanVersionAsync(planVersionId.Value, cancellationToken);
        }
    }

    private async Task EnsurePlanVersionSelectableAsync(
        Guid planVersionId,
        CancellationToken cancellationToken)
    {
        var version = await GetPlanVersionAsync(planVersionId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        if (version.Plan.Status != CatalogStatus.ACTIVE
            || version.EffectiveFrom > now
            || (version.EffectiveTo.HasValue && now >= version.EffectiveTo.Value))
        {
            throw new ConflictException(
                $"PlanVersion '{planVersionId}' is not selectable at the current time.");
        }
    }

    private async Task<PlanVersion> GetPlanVersionAsync(
        Guid planVersionId,
        CancellationToken cancellationToken) =>
        await repository.GetPlanVersionWithPlanAsync(planVersionId, cancellationToken)
            ?? throw new NotFoundException($"PlanVersion '{planVersionId}' was not found.");

    private async Task<AssociationRegistration> GetOwnedForUpdateAsync(
        Guid registrationId,
        Guid accountId,
        CancellationToken cancellationToken) =>
        await repository.GetOwnedForUpdateAsync(registrationId, accountId, cancellationToken)
            ?? throw RegistrationNotFound(registrationId);

    private async Task<AssociationRegistration> GetForUpdateAsync(
        Guid registrationId,
        CancellationToken cancellationToken) =>
        await repository.GetForUpdateAsync(registrationId, cancellationToken)
            ?? throw RegistrationNotFound(registrationId);

    private async Task<AssociationRegistrationResponse> ReloadOwnedAsync(
        Guid registrationId,
        Guid accountId,
        CancellationToken cancellationToken) =>
        Map(await repository.GetOwnedDetailsAsync(
            registrationId,
            accountId,
            cancellationToken)
            ?? throw new InvalidOperationException("The saved registration could not be reloaded."));

    private async Task<AssociationRegistrationResponse> ReloadAdminAsync(
        Guid registrationId,
        CancellationToken cancellationToken) =>
        Map(await repository.GetDetailsAsync(registrationId, cancellationToken)
            ?? throw new InvalidOperationException("The saved registration could not be reloaded."));

    private Guid GetCurrentAccountId() =>
        currentAccount.AccountId
        ?? throw new ForbiddenException(
            "The authenticated principal does not contain a valid account ID.");

    private static void EnsureState(
        AssociationRegistration registration,
        string operation,
        params AssociationRegistrationStatus[] statuses)
    {
        if (!statuses.Contains(registration.Status))
        {
            throw new ConflictException(
                $"Cannot {operation} while registration status is {registration.Status}.");
        }
    }

    private static void EnsureRequiredMessage(string? value, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ApplicationValidationException($"{fieldName} is required.");
        }
    }

    private static NotFoundException RegistrationNotFound(Guid registrationId) =>
        new($"Association registration '{registrationId}' was not found.");

    private static AssociationRegistrationResponse Map(AssociationRegistration registration) =>
        new(
            registration.AssociationRegistrationId,
            registration.SubmittedByAccountId,
            registration.LegalName,
            registration.ShortName,
            registration.ContactEmail,
            registration.ContactPhone,
            registration.AddressText,
            registration.RepresentativeName,
            registration.RepresentativeEmail,
            MapPlanVersion(registration.RequestedPlanVersion),
            registration.Status,
            registration.ApprovedTenantId,
            registration.SubmittedAt,
            registration.ReviewedAt,
            registration.ReviewedByAccountId,
            registration.RejectionReason,
            registration.CreatedAt,
            registration.UpdatedAt,
            registration.Version,
            registration.Documents.OrderBy(item => item.CreatedAt).Select(MapDocument).ToArray(),
            registration.InformationRequests
                .OrderBy(item => item.RequestedAt)
                .Select(MapInformationRequest)
                .ToArray(),
            registration.History.OrderBy(item => item.ChangedAt).Select(MapHistory).ToArray());

    private static AssociationRegistrationListItemResponse MapListItem(
        AssociationRegistration registration) =>
        new(
            registration.AssociationRegistrationId,
            registration.SubmittedByAccountId,
            registration.LegalName,
            registration.ShortName,
            registration.Status,
            MapPlanVersion(registration.RequestedPlanVersion),
            registration.SubmittedAt,
            registration.CreatedAt,
            registration.UpdatedAt,
            registration.Version);

    private static RequestedPlanVersionResponse? MapPlanVersion(PlanVersion? version) =>
        version is null
            ? null
            : new RequestedPlanVersionResponse(
                version.PlanVersionId,
                version.PlanId,
                version.Plan.Code,
                version.Plan.Name,
                version.VersionNo,
                version.PriceAmount,
                version.BillingPeriod,
                version.EffectiveFrom,
                version.EffectiveTo);

    private static AssociationRegistrationDocumentResponse MapDocument(
        AssociationRegistrationDocument document) =>
        new(
            document.AssociationRegistrationDocumentId,
            document.DocumentType,
            document.FileName,
            document.ObjectKey,
            document.MimeType,
            document.Checksum,
            document.UploadedByAccountId,
            document.CreatedAt);

    private static AssociationRegistrationInformationRequestResponse MapInformationRequest(
        AssociationRegistrationInformationRequest request) =>
        new(
            request.InformationRequestId,
            request.RequestedByAccountId,
            request.RequestMessage,
            request.Status,
            request.RequestedAt,
            request.RespondedAt,
            request.ResponseMessage,
            request.ClosedAt);

    private static AssociationRegistrationHistoryResponse MapHistory(
        AssociationRegistrationHistory history) =>
        new(
            history.AssociationRegistrationHistoryId,
            history.FromStatus,
            history.ToStatus,
            history.Reason,
            history.ChangedByAccountId,
            history.ChangedAt);
}
