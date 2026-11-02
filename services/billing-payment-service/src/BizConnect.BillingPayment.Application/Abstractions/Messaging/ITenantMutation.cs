namespace BizConnect.BillingPayment.Application.Abstractions.Messaging;

/// <summary>A mutation that must verify the association is operational before its handler runs.</summary>
public interface ITenantMutation
{
    Guid TenantId { get; }
}

/// <summary>Platform-wide configuration has no tenant; association-owned configuration does.</summary>
public interface IOptionalTenantMutation
{
    Guid? TenantId { get; }
}
