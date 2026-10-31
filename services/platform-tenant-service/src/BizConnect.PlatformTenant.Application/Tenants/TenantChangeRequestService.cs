using BizConnect.Storage;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using static BizConnect.PlatformTenant.Application.Tenants.TenantChangeStatuses;
using static BizConnect.PlatformTenant.Domain.Enums.TenantChangeRequestStatus;

namespace BizConnect.PlatformTenant.Application.Tenants;

/// <summary>
/// An association asks the platform to change its legal name, display name, short name or contacts; the values change
/// only when a Super Admin approves. Every write locks the association row, so a decision and the values it applies are
/// committed together, and every applied value is recorded in the append-only profile history.
/// </summary>
public sealed class TenantChangeRequestService(ITenantChangeRequestRepository repository, ITenantAccessAuthorizer access,
    ICurrentAccount account, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog)
{
    public const int MaximumAttachments = 5, MaximumAttachmentBytes = 5 * 1024 * 1024;
    private Guid Actor => account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");

    // ---------- Association ----------

    public async Task<IReadOnlyList<TenantChangeRequestView>> ListAsync(Guid tenantId, CancellationToken ct)
    {
        Association(tenantId, write: false);
        var current = await repository.CurrentAsync(tenantId, ct);
        var views = new List<TenantChangeRequestView>();
        foreach (var request in (await repository.ListAsync(tenantId, null, ct)).Take(50))
            views.Add(new(request, current, await repository.AttachmentsAsync(request, ct)));
        return views;
    }

    public async Task<TenantChangeRequestView> CreateAsync(Guid tenantId, TenantChangeRequestInput input, CancellationToken ct)
    {
        Association(tenantId, write: true);
        return await WriteAsync(tenantId, true, async unit =>
        {
            if (await unit.HasOpenRequestAsync())
                throw new ConflictException("The association already has an open change request.", "CHANGE_REQUEST_ALREADY_OPEN");
            var now = clock.GetUtcNow();
            var request = new TenantChangeRequest { RequestId = Guid.NewGuid(), TenantId = tenantId, Status = AWAITING_TENANT,
                RequestedByAccountId = Actor, CreatedAt = now, UpdatedAt = now, Version = 1 };
            Propose(request, unit, input);
            unit.Add(request);
            return request;
        }, ct);
    }

    public async Task<TenantChangeRequestView> UpdateAsync(Guid tenantId, Guid requestId, TenantChangeRequestUpdate input, CancellationToken ct)
    {
        Association(tenantId, write: true);
        return await WriteAsync(tenantId, true, async unit =>
        {
            var request = await OwnedAsync(unit, tenantId, requestId, input.Version);
            Require(request.Status == AWAITING_TENANT, "CHANGE_REQUEST_NOT_EDITABLE");
            Propose(request, unit, input);
            Touch(request);
            return request;
        }, ct);
    }

    public async Task<TenantChangeAttachmentInfo> UploadAsync(Guid tenantId, Guid requestId, long version, string name, string mediaType,
        byte[] content, CancellationToken ct, string? documentType = null)
    {
        Association(tenantId, write: true);
        ValidateFile(name, mediaType, content);
        // Evidence names the document type it proves, from the types the Super Admin shows to associations.
        if (string.IsNullOrWhiteSpace(documentType))
            throw new ApplicationValidationException("Choose the document type of this file.", "DOCUMENT_TYPE_REQUIRED");
        var type = (await catalog.ListAsync(ct)).SingleOrDefault(x => x.Code == documentType)
            ?? throw new ConflictException("This document type is not accepted for associations.", "DOCUMENT_TYPE_NOT_ACTIVE");
        var attachment = new TenantChangeAttachment { AttachmentId = Guid.NewGuid(), RequestId = requestId, UploadedByAccountId = Actor,
            DocumentTypeCode = type.Code, DocumentTypeName = type.Name,
            FileName = Path.GetFileName(name.Replace('\\', '/')), ContentType = mediaType, CreatedAt = clock.GetUtcNow() };
        await WriteAsync(tenantId, true, async unit =>
        {
            var request = await OwnedAsync(unit, tenantId, requestId, version);
            Require(request.Status == AWAITING_TENANT, "CHANGE_REQUEST_NOT_EDITABLE");
            Require(await unit.AttachmentCountAsync(requestId) < MaximumAttachments, "ATTACHMENT_LIMIT_REACHED");
            var stored = await storage.PutAsync("tenant-change", requestId, attachment.AttachmentId, content, ct);
            attachment.ObjectKey = stored.ObjectKey; attachment.ChecksumSha256 = stored.ChecksumSha256; attachment.Size = stored.Size;
            unit.Add(attachment);
            Touch(request);
            return request;
        }, ct);
        return new(attachment.AttachmentId, attachment.FileName, attachment.ContentType, content.Length, attachment.CreatedAt, false,
            attachment.DocumentTypeCode, attachment.DocumentTypeName);
    }

    public async Task DeleteAttachmentAsync(Guid tenantId, Guid requestId, Guid attachmentId, long version, CancellationToken ct)
    {
        Association(tenantId, write: true);
        TenantChangeAttachment? removed=null;
        await WriteAsync(tenantId, true, async unit =>
        {
            var request = await OwnedAsync(unit, tenantId, requestId, version);
            Require(request.Status == AWAITING_TENANT, "CHANGE_REQUEST_NOT_EDITABLE");
            var attachment = await unit.AttachmentAsync(requestId, attachmentId) ?? throw new NotFoundException("Attachment was not found.");
            // Evidence already submitted for review stays with the request.
            Require(request.SubmittedAt is null || attachment.CreatedAt > request.SubmittedAt, "ATTACHMENT_ALREADY_SUBMITTED");
            removed=attachment;unit.Remove(attachment);
            Touch(request);
            return request;
        }, ct);
        if(removed is not null)await storage.DeleteAsync("tenant-change",requestId,removed.ObjectKey,ct);
    }

    public async Task<TenantChangeRequestView> SubmitAsync(Guid tenantId, Guid requestId, TenantChangeVersion input, CancellationToken ct)
    {
        Association(tenantId, write: true);
        return await WriteAsync(tenantId, true, async unit =>
        {
            var request = await OwnedAsync(unit, tenantId, requestId, input.Version);
            Require(request.Status == AWAITING_TENANT, "INVALID_CHANGE_REQUEST_TRANSITION");
            Require(HasProposal(request), "CHANGE_REQUEST_EMPTY");
            // A legal name change needs evidence (the association's establishment decision or equivalent).
            Require(request.ProposedLegalName is null || await unit.AttachmentCountAsync(requestId) > 0, "LEGAL_CHANGE_DOCUMENT_REQUIRED");
            request.Status = SUBMITTED;
            request.SubmittedAt = clock.GetUtcNow();
            Touch(request);
            return request;
        }, ct);
    }

    /// <summary>The association takes a submitted request back to edit it; it leaves the platform's queue until sent again.</summary>
    public async Task<TenantChangeRequestView> RecallAsync(Guid tenantId, Guid requestId, TenantChangeVersion input, CancellationToken ct)
    {
        Association(tenantId, write: true);
        return await WriteAsync(tenantId, true, async unit =>
        {
            var request = await OwnedAsync(unit, tenantId, requestId, input.Version);
            Require(request.Status == SUBMITTED, "INVALID_CHANGE_REQUEST_TRANSITION");
            request.Status = AWAITING_TENANT;
            Touch(request);
            return request;
        }, ct);
    }

    public async Task<TenantChangeRequestView> CancelAsync(Guid tenantId, Guid requestId, TenantChangeVersion input, CancellationToken ct)
    {
        Association(tenantId, write: true);
        return await WriteAsync(tenantId, true, async unit =>
        {
            var request = await OwnedAsync(unit, tenantId, requestId, input.Version);
            Require(Open.Contains(request.Status), "INVALID_CHANGE_REQUEST_TRANSITION");
            request.Status = CANCELLED;
            Touch(request);
            return request;
        }, ct);
    }

    public async Task<TenantChangeAttachmentFile> DownloadAsync(Guid? tenantId, Guid requestId, Guid attachmentId, CancellationToken ct)
    {
        var request = await repository.FindAsync(requestId, ct) ?? throw new NotFoundException("Change request was not found.");
        if (tenantId is { } tenant)
        {
            Association(tenant, write: false);
            if (request.TenantId != tenant) throw new NotFoundException("Change request was not found.");
        }
        else Platform();
        var attachment = await repository.AttachmentAsync(requestId, attachmentId, ct) ?? throw new NotFoundException("Attachment was not found.");
        return new(attachment.FileName, attachment.ContentType, await storage.ReadAsync("tenant-change", requestId, attachment.ObjectKey, attachment.ChecksumSha256, attachment.Size, ct));
    }

    public async Task<IReadOnlyList<AssociationDocumentType>> DocumentTypesAsync(Guid tenantId, CancellationToken ct)
    {
        Association(tenantId, write: false);
        return await catalog.ListAsync(ct);
    }

    public async Task<IReadOnlyList<TenantProfileChangeView>> ProfileChangesAsync(Guid tenantId, bool admin, CancellationToken ct)
    {
        if (admin) Platform(); else Association(tenantId, write: false);
        return (await repository.ProfileChangesAsync(tenantId, ct)).Take(200)
            .Select(x => new TenantProfileChangeView(x.ChangeId, x.Field, x.OldValue, x.NewValue, x.Source, x.RequestId, x.ChangedAt)).ToArray();
    }

    // ---------- Platform (Super Admin) ----------

    public async Task<IReadOnlyList<TenantChangeRequestView>> QueueAsync(Guid? tenantId, string? status, CancellationToken ct)
    {
        Platform();
        TenantChangeRequestStatus? filter = null;
        if (status is not null)
        {
            if (!Enum.TryParse<TenantChangeRequestStatus>(status, out var parsed) || !Enum.IsDefined(parsed) || status != parsed.ToString())
                throw new ApplicationValidationException("Unknown change request status.", "INVALID_STATUS");
            filter = parsed;
        }
        // The platform queue shows submitted requests; one association's view shows its whole history.
        var requests = (await repository.ListAsync(tenantId, filter ?? (tenantId is null ? SUBMITTED : null), ct)).Take(100).ToArray();
        var names = await repository.TenantNamesAsync(requests.Select(x => x.TenantId).Distinct().ToArray(), ct);
        var views = new List<TenantChangeRequestView>(requests.Length);
        foreach (var request in requests)
            views.Add(new(request, await repository.CurrentAsync(request.TenantId, ct), await repository.AttachmentsAsync(request, ct),
                names.GetValueOrDefault(request.TenantId)));
        return views;
    }

    public async Task<TenantChangeRequestView> GetAsync(Guid? tenantId, Guid requestId, CancellationToken ct)
    {
        if (tenantId is { } tenant) Association(tenant, write: false); else Platform();
        var request = await repository.FindAsync(requestId, ct) ?? throw new NotFoundException("Change request was not found.");
        if (tenantId is not null && request.TenantId != tenantId) throw new NotFoundException("Change request was not found.");
        var names = await repository.TenantNamesAsync([request.TenantId], ct);
        return new(request, await repository.CurrentAsync(request.TenantId, ct), await repository.AttachmentsAsync(request, ct),
            names.GetValueOrDefault(request.TenantId));
    }

    public Task<TenantChangeRequestView> ApproveAsync(Guid requestId, TenantChangeDecision input, CancellationToken ct) =>
        DecideAsync(requestId, input, (request, unit, now) =>
        {
            Require(request.Status == SUBMITTED, "INVALID_CHANGE_REQUEST_TRANSITION");
            var profile = unit.Profile;
            void Record(string field, string? oldValue, string? newValue)
            {
                if (oldValue == newValue) return;
                unit.Add(new TenantProfileChange { ChangeId = Guid.NewGuid(), TenantId = request.TenantId, Field = field, OldValue = oldValue,
                    NewValue = newValue, Source = TenantProfileChangeSource.REQUEST_APPROVED, RequestId = request.RequestId, ChangedByAccountId = Actor, ChangedAt = now });
            }
            if (request.ProposedLegalName is { } legal) { Record("LEGAL_NAME", unit.Tenant.LegalName, legal); unit.Tenant.ChangeLegalName(legal, now); }
            Record("DISPLAY_NAME", profile.DisplayName, request.ProposedDisplayName ?? profile.DisplayName);
            Record("SHORT_NAME", profile.ShortName, request.ProposedShortName ?? profile.ShortName);
            Record("CONTACT_EMAIL", profile.ContactEmail, request.ProposedContactEmail ?? profile.ContactEmail);
            Record("CONTACT_PHONE", profile.ContactPhone, request.ProposedContactPhone ?? profile.ContactPhone);
            Record("ADDRESS", profile.AddressText, request.ProposedAddressText ?? profile.AddressText);
            profile.Update(request.ProposedDisplayName ?? profile.DisplayName, request.ProposedShortName ?? profile.ShortName, profile.Description,
                request.ProposedContactEmail ?? profile.ContactEmail, request.ProposedContactPhone ?? profile.ContactPhone,
                request.ProposedAddressText ?? profile.AddressText, now);
            request.Status = APPROVED;
            request.DecisionReason = Clean(input.Reason, 2000);
        }, ct);

    public Task<TenantChangeRequestView> RejectAsync(Guid requestId, TenantChangeDecision input, CancellationToken ct) =>
        DecideAsync(requestId, input, (request, _, _) =>
        {
            Require(request.Status == SUBMITTED, "INVALID_CHANGE_REQUEST_TRANSITION");
            request.Status = REJECTED;
            request.DecisionReason = Reason(input.Reason);
        }, ct);

    public Task<TenantChangeRequestView> RequestMoreInfoAsync(Guid requestId, TenantChangeDecision input, CancellationToken ct) =>
        DecideAsync(requestId, input, (request, _, _) =>
        {
            Require(request.Status == SUBMITTED, "INVALID_CHANGE_REQUEST_TRANSITION");
            request.Status = AWAITING_TENANT;
            request.DecisionReason = Reason(input.Reason);
        }, ct);

    // ---------- Shared ----------

    private async Task<TenantChangeRequestView> DecideAsync(Guid requestId, TenantChangeDecision input,
        Action<TenantChangeRequest, ITenantChangeUnit, DateTimeOffset> decide, CancellationToken ct)
    {
        Platform();
        var located = await repository.FindAsync(requestId, ct) ?? throw new NotFoundException("Change request was not found.");
        return await WriteAsync(located.TenantId, false, async unit =>
        {
            var request = await unit.RequestAsync(requestId) ?? throw new NotFoundException("Change request was not found.");
            CheckVersion(request, input.Version);
            var now = clock.GetUtcNow();
            decide(request, unit, now);
            request.DecidedByAccountId = Actor;
            if (request.Status is APPROVED or REJECTED) request.DecidedAt = now;
            Touch(request);
            return request;
        }, ct);
    }

    private async Task<TenantChangeRequestView> WriteAsync(Guid tenantId, bool requireOperational,
        Func<ITenantChangeUnit, Task<TenantChangeRequest>> work, CancellationToken ct)
    {
        var request = await repository.WriteAsync(tenantId, requireOperational, work, ct);
        return new(request, await repository.CurrentAsync(tenantId, ct), await repository.AttachmentsAsync(request, ct));
    }

    private static async Task<TenantChangeRequest> OwnedAsync(ITenantChangeUnit unit, Guid tenantId, Guid requestId, long version)
    {
        var request = await unit.RequestAsync(requestId);
        if (request is null || request.TenantId != tenantId) throw new NotFoundException("Change request was not found.");
        CheckVersion(request, version);
        return request;
    }

    /// <summary>Stores only values that differ from the current ones and validates the resulting profile.</summary>
    private static void Propose(TenantChangeRequest request, ITenantChangeUnit unit, TenantChangeRequestInput input)
    {
        request.Reason = Text(input.Reason, 10, 2000, "CHANGE_REQUEST_REASON_REQUIRED");
        var profile = unit.Profile;
        request.ProposedLegalName = Differs(Guarded(input.LegalName, 255, "LegalName"), unit.Tenant.LegalName);
        request.ProposedDisplayName = Differs(ProfileValidation.Text(Blank(input.DisplayName), 255, "DisplayName"), profile.DisplayName);
        request.ProposedShortName = Differs(ProfileValidation.Text(Blank(input.ShortName), 100, "ShortName"), profile.ShortName);
        request.ProposedContactEmail = Differs(ProfileValidation.Email(Blank(input.ContactEmail)), profile.ContactEmail);
        request.ProposedContactPhone = Differs(ProfileValidation.Phone(Blank(input.ContactPhone)), profile.ContactPhone);
        request.ProposedAddressText = Differs(ProfileValidation.Text(Blank(input.AddressText), 500, "AddressText"), profile.AddressText);
        Require(HasProposal(request), "CHANGE_REQUEST_EMPTY");
    }

    private void Association(Guid tenantId, bool write)
    {
        if (account.IsSuperAdmin) throw new ForbiddenException("Use the platform workspace.");
        access.EnsureTenantAccess(tenantId, write ? TenantPermissions.ProfileUpdate : TenantPermissions.ProfileRead);
    }

    private void Platform()
    {
        if (!account.IsSuperAdmin) throw new ForbiddenException("Super Admin is required.");
    }

    private static void ValidateFile(string name, string mediaType, byte[] content)
    {
        if (content.Length is < 12 or > MaximumAttachmentBytes || string.IsNullOrWhiteSpace(name) || name.Length > 200 || name.Any(char.IsControl))
            throw new ApplicationValidationException("Attachment must be a file of at most 5 MB.", "ATTACHMENT_INVALID");
        var valid = mediaType switch
        {
            "application/pdf" => content.AsSpan(0, 5).SequenceEqual("%PDF-"u8),
            "image/png" => content.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            "image/jpeg" => content[0] == 255 && content[1] == 216 && content[2] == 255,
            _ => false
        };
        if (!valid) throw new ApplicationValidationException("Only PDF, PNG and JPEG files are accepted.", "ATTACHMENT_INVALID");
    }

    private static bool HasProposal(TenantChangeRequest r) => r.ProposedLegalName is not null || r.ProposedDisplayName is not null
        || r.ProposedShortName is not null || r.ProposedContactEmail is not null || r.ProposedContactPhone is not null || r.ProposedAddressText is not null;
    private static void CheckVersion(TenantChangeRequest request, long version)
    {
        if (request.Version != version) throw new ConflictException("Change request changed; reload before saving.", "CONCURRENCY_CONFLICT");
    }
    private void Touch(TenantChangeRequest request) { request.UpdatedAt = clock.GetUtcNow(); request.Version++; }
    private static void Require(bool allowed, string code)
    {
        if (!allowed) throw new ConflictException(code, code);
    }
    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
    private static string? Differs(string? proposed, string? current) => proposed is not null && proposed != current ? proposed : null;
    private static string? Guarded(string? value, int max, string field) =>
        string.IsNullOrWhiteSpace(value) ? null : ProfileValidation.Text(value, max, field, required: true);
    private static string Reason(string? value) => Text(value, 5, 2000, "DECISION_REASON_REQUIRED");
    private static string? Clean(string? value, int max) => string.IsNullOrWhiteSpace(value) ? null : Text(value, 1, max, "DECISION_REASON_INVALID");
    private static string Text(string? value, int min, int max, string code)
    {
        var clean = value?.Trim() ?? "";
        if (clean.Length < min || clean.Length > max || clean.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')))
            throw new ApplicationValidationException("Invalid text.", code);
        return clean;
    }
}
