using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using System.Text.RegularExpressions;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Registrations;
namespace BizConnect.CompanyMembership.Application.Features.Companies;
public static class CompanyProfileRules
{
    // 10 digits for an independent taxpayer; a dependent unit (branch) adds a 3-digit suffix: 0123456789-001.
    private static readonly Regex Tax = new(@"\A[0-9]{10}(-[0-9]{3})?\z", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    private static readonly int[] TaxWeights = [31, 29, 23, 19, 17, 13, 7, 5, 3];
    private static readonly Regex Phone = new(@"\A0[0-9]{9}\z", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    /// <summary>Canonical tax ID: a dependent unit's 13 digits are stored with the dash, whether or not it was typed.</summary>
    public static string TaxId(string value)
    {
        var clean = value.Trim().Replace(" ", "");
        return clean.Length == 13 && clean.All(char.IsAsciiDigit) ? clean[..10] + "-" + clean[10..] : clean;
    }

    /// <summary>Whether a canonical tax ID has the shape of one (10 digits, or 13 for a dependent unit).</summary>
    public static bool TaxIdFormat(string taxId) => Tax.IsMatch(taxId);

    /// <summary>A newly entered tax ID must be one the tax authority can issue: the 10th digit checks the first nine
    /// (weights 31, 29, 23, 19, 17, 13, 7, 5, 3; check = 10 - sum mod 11) and a dependent unit's suffix is 001-999.
    /// Only new or changed values are checked, so stored identities keep working.</summary>
    public static void RequireIssuableTaxId(string taxId)
    {
        Rules.Require(Tax.IsMatch(taxId), 400, "COMPANY_TAX_ID_INVALID");
        var sum = 0;
        for (var i = 0; i < TaxWeights.Length; i++)
            sum += TaxWeights[i] * (taxId[i] - '0');
        Rules.Require(10 - sum % 11 == taxId[9] - '0' && !taxId.EndsWith("-000", StringComparison.Ordinal), 400, "COMPANY_TAX_ID_INVALID");
    }

    public static string PhoneNumber(string? value) => value?.Trim() ?? "";
    private static void Text(string? value, string field, int min, int max, bool multiline = false)
    {
        var clean = value?.Trim() ?? "";
        Rules.Require(!string.IsNullOrWhiteSpace(clean), 400, "COMPANY_" + field + "_REQUIRED");
        Rules.Require(clean.Length >= min && clean.Length <= max && !clean.Any(c => char.IsControl(c) && !(multiline && (c == '\r' || c == '\n' || c == '\t'))), 400, "COMPANY_" + field + "_INVALID");
    }

    public static void Validate(ProfileFields input, TimeProvider clock)
    {
        ValidateVerified(input.DisplayName, input.Email, input.Phone, input.Address, input.FoundedDate, clock);
        ValidateFree(input.Description, input.LogoObjectKey);
    }

    /// <summary>Values the owner may change freely (they are only recorded in the profile history).</summary>
    public static void ValidateFree(string? description, string? logoObjectKey)
    {
        Text(description, "DESCRIPTION", 10, 4000, multiline: true);
        Rules.Require(logoObjectKey is null || logoObjectKey.Trim().Length <= 500, 400, "COMPANY_LOGO_REFERENCE_INVALID");
    }

    /// <summary>Legal identity: only the platform changes it, on an approved change request.</summary>
    public static void ValidateLegal(string? legalName, string? taxId)
    {
        Text(legalName, "LEGAL_NAME", 2, 255);
        Rules.Require(!string.IsNullOrWhiteSpace(taxId), 400, "COMPANY_TAX_ID_REQUIRED");
        Rules.Require(Tax.IsMatch(TaxId(taxId!)), 400, "COMPANY_TAX_ID_INVALID");
    }

    /// <summary>Identity and contact values the platform verifies before they change.</summary>
    public static void ValidateVerified(string? displayName, string? emailValue, string? phone, string? address, DateOnly? foundedDate, TimeProvider clock)
    {
        Text(displayName, "DISPLAY_NAME", 2, 255);
        Text(emailValue, "EMAIL", 3, 320);
        var email = emailValue!.Trim();
        Rules.Require(new EmailAddressAttribute().IsValid(email) && MailAddress.TryCreate(email, out var parsed) && string.Equals(parsed.Address, email, StringComparison.OrdinalIgnoreCase) && parsed.Host.Contains('.'), 400, "COMPANY_EMAIL_INVALID");
        Text(phone, "PHONE", 10, 10);
        Rules.Require(Phone.IsMatch(PhoneNumber(phone)), 400, "COMPANY_PHONE_INVALID");
        Text(address, "ADDRESS", 5, 500);
        Rules.Require(foundedDate is not null, 400, "COMPANY_FOUNDED_DATE_REQUIRED");
        // BizConnect's Vietnamese business date is independent of the server's operating-system timezone.
        var today = DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)).DateTime);
        Rules.Require(foundedDate >= new DateOnly(1900, 1, 1) && foundedDate <= today, 400, "COMPANY_FOUNDED_DATE_INVALID");
    }

    public static void Validate(RegistrationInput input, TimeProvider clock)
    {
        Validate((ProfileFields)input, clock);
        ValidateLegal(input.LegalName, input.TaxId);
    }

    public static void Validate(Company company, TimeProvider clock) => Validate(new RegistrationInput { TaxId = company.TaxId, LegalName = company.LegalName, DisplayName = company.DisplayName, Email = company.Email, Phone = company.Phone, Address = company.Address, FoundedDate = company.FoundedDate, Description = company.Description, LogoObjectKey = company.LogoObjectKey }, clock);
}
