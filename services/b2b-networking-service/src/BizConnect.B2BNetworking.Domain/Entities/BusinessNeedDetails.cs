using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed record BusinessNeedDetails(string Title, string Description, string NeedType,
    BusinessNeedTradeDetails? Trade = null, Guid? ProductCategoryId = null);
