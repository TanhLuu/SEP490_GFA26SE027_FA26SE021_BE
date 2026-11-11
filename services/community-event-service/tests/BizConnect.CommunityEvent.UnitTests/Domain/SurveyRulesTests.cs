using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Exceptions;

namespace BizConnect.CommunityEvent.UnitTests.Domain;

// FN-045-01 Create and edit surveys
public sealed class SurveyRulesTests
{

    [Fact, UnitCase("FN-045-01", "UTCID02", "A", Pre = "AA creates a survey", Input = "Single-choice question with options 'Same' and 'same'",
        Return = "Survey not created", Exception = "InputValidationException (duplicate option labels)")]
    public void FN045_01_UTCID02_RejectsDuplicateChoiceLabels()
    {
        Assert.Throws<InputValidationException>(() => SurveyRules.Create(TestData.Tenant, TestData.Account, "Survey", null, false, null, null, [new(SurveyAudienceType.ALL_MEMBERS)], [new("Choice", SurveyQuestionType.SINGLE_CHOICE, true, Options: [new("Same"), new("same")])], TestData.Now));
    }
}
