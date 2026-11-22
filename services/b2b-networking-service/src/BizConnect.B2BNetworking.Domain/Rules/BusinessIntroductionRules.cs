using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class BusinessIntroductionRules
{
    public static BusinessIntroduction Send(string type, Guid introducer, Guid from, Guid to, Guid? need,
        string? message, DateTimeOffset now)
    {
        _ = CompanyPairRules.Create(from, to);
        if (!DomainEnum.TryParse<IntroducerType>(type, out var introducerType) || introducer == Guid.Empty || need == Guid.Empty)
            throw new NetworkingRuleViolation("INVALID_INTRODUCTION");
        // An introduction is made by a third company; introducing oneself is simply a connection request.
        if (introducer == from || introducer == to)
            throw new NetworkingRuleViolation("SELF_INTRODUCTION_NOT_ALLOWED");
        return new()
        {
            IntroductionId = Guid.NewGuid(),
            IntroducerType = introducerType,
            IntroducerId = introducer,
            FromCompanyId = from,
            ToCompanyId = to,
            BusinessNeedId = need,
            Message = NetworkingPolicy.OptionalText(message),
            CreatedAt = now.ToUniversalTime()
        };
    }
    public static void Respond(this BusinessIntroduction businessIntroduction, Guid company, bool accept)
    {
        if (company != businessIntroduction.ToCompanyId) throw new NetworkingRuleViolation("INTRODUCTION_RECIPIENT_REQUIRED");
        if (businessIntroduction.Status != IntroductionStatus.SENT) throw new NetworkingRuleViolation("INTRODUCTION_STATE_CONFLICT", true);
        businessIntroduction.Status = accept ? IntroductionStatus.ACCEPTED : IntroductionStatus.DECLINED;
    }
}
