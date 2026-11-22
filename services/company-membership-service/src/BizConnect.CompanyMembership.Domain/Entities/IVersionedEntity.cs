namespace BizConnect.CompanyMembership.Domain.Entities;

public interface IVersionedEntity
{
    long Version { get; set; }
}
