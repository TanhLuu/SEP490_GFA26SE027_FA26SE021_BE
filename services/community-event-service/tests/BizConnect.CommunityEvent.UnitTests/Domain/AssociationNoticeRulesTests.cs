using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Domain;

// FN-043-05 Send, remind and track association notices
public sealed class AssociationNoticeRulesTests
{
    private static string Invalid(Action action) => Assert.Throws<InputValidationException>(action).Code;

    private static void Create(string title = "Dời đại hội", NoticeAudienceType audience = NoticeAudienceType.ALL_MEMBERS, Guid[]? packages = null, int? days = null) =>
        AssociationNoticeRules.Create(TestData.Tenant, TestData.Account, title, "Nội dung", NoticePriority.NORMAL, audience, packages, days, TestData.Now);

    [Fact, UnitCase("FN-043-05", "UTCID01", "N", Pre = "Association manager", Input = "title '  Dời đại hội  ', all members, important",
        Return = "Notice SENDING, title trimmed, no recipients yet")]
    public void FN043_05_UTCID01_CreatesSendingNotice()
    {
        var notice = AssociationNoticeRules.Create(TestData.Tenant, TestData.Account, "  Dời đại hội  ", "Nội dung", NoticePriority.IMPORTANT,
            NoticeAudienceType.ALL_MEMBERS, null, null, TestData.Now);

        Assert.Equal(("Dời đại hội", NoticeStatus.SENDING, 0), (notice.Title, notice.Status, notice.RecipientCount));
    }

    [Fact, UnitCase("FN-043-05", "UTCID04", "A", Pre = "Association manager", Input = "empty title", Return = "No notice",
        Exception = "InputValidationException COMMUNITY_TEXT_INVALID")]
    public void FN043_05_UTCID04_TitleIsRequired() => Assert.Equal("COMMUNITY_TEXT_INVALID", Invalid(() => Create(title: " ")));

    [Fact, UnitCase("FN-043-05", "UTCID10", "B", Pre = "Title max 150 characters", Input = "title of 150 / 151 characters", Return = "150 accepted; 151 rejected",
        Exception = "InputValidationException COMMUNITY_TEXT_INVALID (151)")]
    public void FN043_05_UTCID10_TitleLimit()
    {
        Create(title: new string('a', 150));
        Assert.Equal("COMMUNITY_TEXT_INVALID", Invalid(() => Create(title: new string('a', 151))));
    }

    [Fact, UnitCase("FN-043-05", "UTCID11", "B", Pre = "Expiring audience 1–90 days", Input = "expiring within 90 / 91 days", Return = "90 accepted; 91 rejected",
        Exception = "InputValidationException NOTICE_AUDIENCE_INVALID (91)")]
    public void FN043_05_UTCID11_ExpiringWindowLimit()
    {
        Create(audience: NoticeAudienceType.EXPIRING_MEMBERS, days: 90);
        Assert.Equal("NOTICE_AUDIENCE_INVALID", Invalid(() => Create(audience: NoticeAudienceType.EXPIRING_MEMBERS, days: 91)));
    }

}
