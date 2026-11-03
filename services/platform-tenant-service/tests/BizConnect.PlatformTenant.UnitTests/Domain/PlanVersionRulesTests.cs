using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;

namespace BizConnect.PlatformTenant.UnitTests.Domain;

// FN-015-02 Create price and benefits version
public sealed class PlanVersionRulesTests
{

    [Fact, UnitCase("FN-015-02", "UTCID01", "A", Pre = "Valid stored state", Input = "Same feature id twice",
        Return = "Invalid immutable snapshot rejected", Exception = "DomainValidationException")]
    public void FN015_02_UTCID01_DuplicateFeatureMappingIsRejected()
    {
        var id = Guid.NewGuid();

        Assert.Throws<DomainValidationException>(() => PlanVersionRules.Create(Guid.NewGuid(), 1, 100_000, BillingPeriod.YEARLY, TestData.Now, null, TestData.Now, [id, id], []));
    }
}
