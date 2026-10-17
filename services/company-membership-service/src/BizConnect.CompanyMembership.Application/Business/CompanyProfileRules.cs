using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using System.Text.RegularExpressions;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Business;

public static class CompanyProfileRules
{
    private static readonly Regex Tax = new(@"^[0-9]{10}(?:-?[0-9]{3})?$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    private static readonly Regex Phone = new(@"^\+?[0-9]{8,15}$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    public static string TaxId(string value) => value.Trim().Replace("-", "");
    public static string PhoneNumber(string? value) => Regex.Replace(value?.Trim() ?? "", @"[\s().-]", "");

    private static void Text(string? value, string field, int min, int max, bool multiline = false)
    {
        var clean = value?.Trim() ?? "";
        Rules.Require(!string.IsNullOrWhiteSpace(clean), 400, "COMPANY_" + field + "_REQUIRED");
        Rules.Require(clean.Length >= min && clean.Length <= max
            && !clean.Any(c => char.IsControl(c) && !(multiline && (c == '\r' || c == '\n' || c == '\t'))),
            400, "COMPANY_" + field + "_INVALID");
    }
    public static void Validate(ProfileFields input, TimeProvider clock)
    {
        Text(input.DisplayName, "DISPLAY_NAME", 2, 255);
        Text(input.Email, "EMAIL", 3, 320);
        var email = input.Email!.Trim();
        Rules.Require(new EmailAddressAttribute().IsValid(email) && MailAddress.TryCreate(email, out var parsed)
            && string.Equals(parsed.Address, email, StringComparison.OrdinalIgnoreCase)
            && parsed.Host.Contains('.'), 400, "COMPANY_EMAIL_INVALID");
        Text(input.Phone, "PHONE", 8, 50);
        Rules.Require(Phone.IsMatch(PhoneNumber(input.Phone)), 400, "COMPANY_PHONE_INVALID");
        Text(input.Address, "ADDRESS", 5, 500);
        Rules.Require(input.FoundedDate is not null, 400, "COMPANY_FOUNDED_DATE_REQUIRED");
        // BizConnect's Vietnamese business date is independent of the server's operating-system timezone.
        var today = DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)).DateTime);
        Rules.Require(input.FoundedDate >= new DateOnly(1900, 1, 1) && input.FoundedDate <= today,
            400, "COMPANY_FOUNDED_DATE_INVALID");
        Text(input.Description, "DESCRIPTION", 10, 4000, multiline: true);
        Rules.Require(input.LogoObjectKey is null || input.LogoObjectKey.Trim().Length <= 500,
            400, "COMPANY_LOGO_REFERENCE_INVALID");
    }
    public static void Validate(RegistrationInput input, TimeProvider clock)
    {
        Validate((ProfileFields)input, clock);
        Text(input.LegalName, "LEGAL_NAME", 2, 255);
        Rules.Require(!string.IsNullOrWhiteSpace(input.TaxId), 400, "COMPANY_TAX_ID_REQUIRED");
        Rules.Require(Tax.IsMatch(input.TaxId.Trim()), 400, "COMPANY_TAX_ID_INVALID");
    }
    public static void Validate(Company company, TimeProvider clock) => Validate(new RegistrationInput
    {
        TaxId = company.TaxId, LegalName = company.LegalName, DisplayName = company.DisplayName,
        Email = company.Email, Phone = company.Phone, Address = company.Address,
        FoundedDate = company.FoundedDate, Description = company.Description, LogoObjectKey = company.LogoObjectKey
    }, clock);
}
