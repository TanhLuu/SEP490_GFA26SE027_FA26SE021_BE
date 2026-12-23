namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
public interface IAssociationNameLookup
{
    /// <summary>Display name of the association, or null when Platform cannot give it: a missing name never blocks a message.</summary>
    Task<string?> FindNameAsync(Guid tenantId, CancellationToken ct);
}
