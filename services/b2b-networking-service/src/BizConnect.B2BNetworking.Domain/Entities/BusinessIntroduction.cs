using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed class BusinessIntroduction
{
    public Guid IntroductionId { get; set; }
    public IntroducerType IntroducerType { get; set; }
    public Guid? IntroducerId { get; set; }
    public Guid FromCompanyId { get; set; }
    public Guid ToCompanyId { get; set; }
    public Guid? BusinessNeedId { get; set; }
    public string? Message { get; set; }
    public IntroductionStatus Status { get; set; } = IntroductionStatus.SENT;
    public DateTimeOffset CreatedAt { get; set; }
}
