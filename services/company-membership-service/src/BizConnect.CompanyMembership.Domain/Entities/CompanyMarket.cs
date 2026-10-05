using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class CompanyMarket
{
    public Guid CompanyMarketId { get; set; }
    public Guid CompanyId { get; set; }
    public MarketType MarketType { get; set; }
    public string MarketCode { get; set; } = string.Empty;
    public string MarketName { get; set; } = string.Empty;
    public bool IsPrimary { get; set; }
}
