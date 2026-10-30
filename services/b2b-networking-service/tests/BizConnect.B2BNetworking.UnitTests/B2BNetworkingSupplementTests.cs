using BizConnect.B2BNetworking.Domain;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

// Bổ sung Report 5: các Function chưa có ca unit (FN-039-01, FN-044-01).
public class B2BNetworkingSupplementTests
{
    private readonly DateTimeOffset _now = new(2026, 10, 29, 3, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "FN-039-01-TC02: Gửi lời giới thiệu hợp lệ giữa hai doanh nghiệp")]
    public void FN039_01_TC02_BusinessIntroduction_Send_Valid_Sent()
    {
        var introducer = Guid.NewGuid();
        var from = Guid.NewGuid();
        var to = Guid.NewGuid();

        var intro = BusinessIntroduction.Send("BUSINESS", introducer, from, to, null, "  Hai ben cung linh vuc logistics  ", _now);

        Assert.Equal(IntroductionStatus.SENT, intro.Status);
        Assert.Equal(IntroducerType.BUSINESS, intro.IntroducerType);
        Assert.Equal(from, intro.FromCompanyId);
        Assert.Equal(to, intro.ToCompanyId);
        Assert.Equal("Hai ben cung linh vuc logistics", intro.Message);
    }

    [Fact(DisplayName = "FN-039-01-TC03: Giới thiệu doanh nghiệp với chính nó")]
    public void FN039_01_TC03_BusinessIntroduction_Send_SameCompany_Throws()
    {
        var company = Guid.NewGuid();

        var ex = Assert.Throws<NetworkingRuleViolation>(() =>
            BusinessIntroduction.Send("BUSINESS", Guid.NewGuid(), company, company, null, null, _now));
        Assert.Equal("INVALID_CONNECTION_PAIR", ex.Message);
    }

    [Fact(DisplayName = "FN-039-01-TC04: Lời nhắn giới thiệu dài 4000 và 4001 ký tự")]
    public void FN039_01_TC04_BusinessIntroduction_Send_MessageLengthBoundary()
    {
        var atMax = BusinessIntroduction.Send("BUSINESS", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, new string('m', 4000), _now);
        Assert.Equal(4000, atMax.Message!.Length);

        var ex = Assert.Throws<NetworkingRuleViolation>(() =>
            BusinessIntroduction.Send("BUSINESS", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, new string('m', 4001), _now));
        Assert.Equal("INVALID_NETWORKING_TEXT", ex.Message);
    }

    [Fact(DisplayName = "FN-044-01-TC04: Tạo đơn vị đo hợp lệ")]
    public void FN044_01_TC04_MeasurementUnit_Create_Valid_GeneratesCode()
    {
        var unit = MeasurementUnit.Create("  Tấn  ", true, _now);

        Assert.Equal("Tấn", unit.Name);
        Assert.True(unit.IsActive);
        Assert.StartsWith("DVT-", unit.Code);
        Assert.Equal(0, unit.Version);
    }

    [Fact(DisplayName = "FN-044-01-TC05: Tên đơn vị đo dài 100 và 101 ký tự")]
    public void FN044_01_TC05_MeasurementUnit_Create_NameLengthBoundary()
    {
        Assert.Equal(100, MeasurementUnit.Create(new string('k', 100), true, _now).Name.Length);

        var ex = Assert.Throws<BusinessNeedRuleViolation>(() => MeasurementUnit.Create(new string('k', 101), true, _now));
        Assert.Equal("INVALID_MEASUREMENT_UNIT", ex.Message);
    }

    [Fact(DisplayName = "FN-044-01-TC06: Sửa đơn vị đo bằng version cũ")]
    public void FN044_01_TC06_MeasurementUnit_Update_StaleVersion_Throws()
    {
        var unit = MeasurementUnit.Create("Kg", true, _now);
        unit.Update("Kilogram", true, 0, _now.AddMinutes(1));

        var ex = Assert.Throws<BusinessNeedRuleViolation>(() => unit.Update("Kilo", false, 0, _now.AddMinutes(2)));

        Assert.Equal("MEASUREMENT_UNIT_VERSION_CONFLICT", ex.Message);
        Assert.Equal("Kilogram", unit.Name);
        Assert.Equal(1, unit.Version);
    }
}
