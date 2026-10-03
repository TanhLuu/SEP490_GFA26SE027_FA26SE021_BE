namespace BizConnect.PlatformTenant.Application.Abstractions;

public interface ITenantIdentityGenerator
{
    (Guid TenantId, string TenantCode) Generate(string? preferredName, string legalName);
}
