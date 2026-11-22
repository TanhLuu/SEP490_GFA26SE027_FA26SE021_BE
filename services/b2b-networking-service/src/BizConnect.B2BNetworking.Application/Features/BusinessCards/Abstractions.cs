namespace BizConnect.B2BNetworking.Application.Features.BusinessCards;

// A public routing identifier, never an authorization credential or a manually entered code.
public static class CompanyCardQr
{
    private const string Prefix = "bizconnect:company:v1:";
    public static string For(Guid company) => company != Guid.Empty ? Prefix + company.ToString("D") : throw new ArgumentException("Company is required.");
    public static Guid? Read(string? value) => value is not null && value.StartsWith(Prefix, StringComparison.Ordinal)
        && Guid.TryParseExact(value[Prefix.Length..], "D", out var company) && company != Guid.Empty
        && value == For(company) ? company : null;
}
public sealed record BusinessCardIndustry(Guid IndustryId, string Name);
public sealed record BusinessCardDetails(Guid CompanyId, string CompanyDisplayName, string? RepresentativeName,
    string? LegalName, string? TaxId, string? Description, string? Email, string? Phone, string? Address,
    DateOnly? FoundedDate, bool Verified, IReadOnlyList<BusinessCardIndustry> Industries);
public sealed record PersonalBusinessCardView(BusinessCardDetails Details, string QrData);
public interface IBusinessCardProfiles
{
    Task<BusinessCardDetails> ReadAsync(Guid company, bool own, CancellationToken ct);
}
