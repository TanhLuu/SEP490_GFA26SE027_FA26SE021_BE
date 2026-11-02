namespace BizConnect.CompanyMembership.Application.Abstractions.Messaging;

/// <summary>A mutation that must verify the association is operational before its handler runs.</summary>
public interface ITenantMutation
{
    Guid TenantId { get; }
}
