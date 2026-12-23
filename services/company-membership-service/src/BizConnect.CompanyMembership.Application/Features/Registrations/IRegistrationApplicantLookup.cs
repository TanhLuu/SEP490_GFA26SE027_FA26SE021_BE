namespace BizConnect.CompanyMembership.Application.Features.Registrations;
/// <summary>Where the platform writes to an applicant about their registration: the verified sign-in e-mail, never the
/// address typed into the company profile.</summary>
public sealed record RegistrationApplicant(Guid AccountId, string Email, string DisplayName);
public interface IRegistrationApplicantLookup
{
    /// <summary>Null when the account is closed, suspended or has no verified e-mail: nobody can be written to.</summary>
    Task<RegistrationApplicant?> FindAsync(Guid accountId, CancellationToken ct);
}
