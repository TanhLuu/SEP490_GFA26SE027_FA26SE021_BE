namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
public interface ICompanyOwnerOutboxPublisher
{
    Task<bool> DispatchOneAsync(CancellationToken ct);
}

public interface IMembershipOutboxPublisher
{
    Task<bool> DispatchOneAsync(CancellationToken ct);
}

public interface IInvitationOutboxPublisher
{
    Task<bool> DispatchOneAsync(CancellationToken ct, Guid? invitationId = null);
}
