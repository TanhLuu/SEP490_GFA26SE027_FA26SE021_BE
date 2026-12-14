using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.Tenants;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
public static class TenantChangeRequestRules
{
    public const int MaximumAttachments = 5, MaximumAttachmentBytes = 5 * 1024 * 1024;
    internal static async Task<TenantChangeRequest> OwnedAsync(ITenantChangeUnit unit, Guid tenantId, Guid requestId, long version)
    {
        var request = await unit.RequestAsync(requestId);
        if (request is null || request.TenantId != tenantId)
            throw new NotFoundException("Change request was not found.");
        CheckVersion(request, version);
        return request;
    }

    /// <summary>Stores only values that differ from the current ones and validates the resulting profile.</summary>
    internal static void Propose(TenantChangeRequest request, ITenantChangeUnit unit, TenantChangeRequestInput input)
    {
        request.Reason = Text(input.Reason, 10, 2000, "CHANGE_REQUEST_REASON_REQUIRED");
        var profile = unit.Profile;
        request.ProposedLegalName = Differs(Guarded(input.LegalName, 255, "LegalName"), unit.Tenant.LegalName);
        request.ProposedTaxId = Differs(string.IsNullOrWhiteSpace(input.TaxId) ? null : TenantTaxIdRules.Normalize(input.TaxId), unit.Tenant.TaxId);
        if (request.ProposedTaxId is not null)
            TenantTaxIdRules.Issuable(request.ProposedTaxId);
        request.ProposedDisplayName = Differs(ProfileValidation.Text(Blank(input.DisplayName), 255, "DisplayName"), profile.DisplayName);
        request.ProposedShortName = Differs(ProfileValidation.Text(Blank(input.ShortName), 100, "ShortName"), profile.ShortName);
        request.ProposedContactEmail = Differs(ProfileValidation.Email(Blank(input.ContactEmail)), profile.ContactEmail);
        request.ProposedContactPhone = Differs(ProfileValidation.Phone(Blank(input.ContactPhone)), profile.ContactPhone);
        request.ProposedAddressText = Differs(ProfileValidation.Text(Blank(input.AddressText), 500, "AddressText"), profile.AddressText);
        Require(HasProposal(request), "CHANGE_REQUEST_EMPTY");
    }

    internal static void ValidateFile(string name, string mediaType, byte[] content)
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
        if (!valid)
            throw new ApplicationValidationException("Only PDF, PNG and JPEG files are accepted.", "ATTACHMENT_INVALID");
    }

    /// <summary>A proposed tax ID must not belong to another association (checked again when the platform approves).</summary>
    internal static async Task RequireFreeTaxIdAsync(TenantChangeRequest request, ITenantChangeUnit unit)
    {
        if (request.ProposedTaxId is { } taxId && await unit.TaxIdTakenAsync(taxId))
            throw new ConflictException("The tax ID belongs to another association.", "TENANT_TAX_ID_IN_USE");
    }

    internal static bool HasProposal(TenantChangeRequest r) => r.ProposedLegalName is not null || r.ProposedTaxId is not null || r.ProposedDisplayName is not null || r.ProposedShortName is not null || r.ProposedContactEmail is not null || r.ProposedContactPhone is not null || r.ProposedAddressText is not null;
    internal static void CheckVersion(TenantChangeRequest request, long version)
    {
        if (request.Version != version)
            throw new ConflictException("Change request changed; reload before saving.", "CONCURRENCY_CONFLICT");
    }

    internal static void Require(bool allowed, string code)
    {
        if (!allowed)
            throw new ConflictException(code, code);
    }

    internal static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
    internal static string? Differs(string? proposed, string? current) => proposed is not null && proposed != current ? proposed : null;
    internal static string? Guarded(string? value, int max, string field) => string.IsNullOrWhiteSpace(value) ? null : ProfileValidation.Text(value, max, field, required: true);
    internal static string Reason(string? value) => Text(value, 5, 2000, "DECISION_REASON_REQUIRED");
    internal static string? Clean(string? value, int max) => string.IsNullOrWhiteSpace(value) ? null : Text(value, 1, max, "DECISION_REASON_INVALID");
    internal static string Text(string? value, int min, int max, string code)
    {
        var clean = value?.Trim() ?? "";
        if (clean.Length < min || clean.Length > max || clean.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')))
            throw new ApplicationValidationException("Invalid text.", code);
        return clean;
    }
}
