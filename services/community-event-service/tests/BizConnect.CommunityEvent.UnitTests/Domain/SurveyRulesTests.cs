using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Exceptions;

namespace BizConnect.CommunityEvent.UnitTests.Domain;

// FN-045-01 Create and edit survey
public sealed class SurveyRulesTests
{

    [Fact, UnitCase("FN-045-01", "UTCID01", "A", Pre = "Valid stored state", Input = "SurveyRules: rejects Duplicate Choice Labels",
        Return = "No result; mutation is rejected", Exception = "InputValidationException")]
    public void FN045_01_UTCID01_RejectsDuplicateChoiceLabels()
    {
        Assert.Throws<InputValidationException>(() => SurveyRules.Create(TestData.Tenant, TestData.Account, "Survey", null, false, null, null, [new(SurveyAudienceType.ALL_MEMBERS)], [new("Choice", SurveyQuestionType.SINGLE_CHOICE, true, Options: [new("Same"), new("same")])], TestData.Now));
    }
}
