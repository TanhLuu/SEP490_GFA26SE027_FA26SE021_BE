using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Domain.Events;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

// Bổ sung Report 5: các Function chưa có ca unit (FN-050-02).
public class CommunityEventSupplementTests
{
    private readonly DateTimeOffset _t0 = new(2026, 10, 29, 3, 0, 0, TimeSpan.Zero);

    private (Event Event, EventRegistration Registration) OpenEventWithRegistration()
    {
        var config = new EventConfiguration("Hoi nghi", _t0.AddHours(2), _t0.AddHours(4), ContentVisibility.PUBLIC, false, 50,
            _t0.AddHours(-1), _t0.AddHours(1), "Mo ta", "Hoi truong A");
        var evt = Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0.AddHours(-2));
        evt.Transition("publish", _t0.AddHours(-2));
        evt.Transition("open", _t0.AddHours(-1));
        return (evt, EventRegistration.Create(evt, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 0, _t0));
    }

    [Fact(DisplayName = "FN-050-02-TC03: Hủy đăng ký CONFIRMED trước giờ bắt đầu")]
    public void FN050_02_TC03_EventRegistration_Cancel_BeforeStart_Cancelled()
    {
        var (evt, reg) = OpenEventWithRegistration();
        Assert.Equal(EventRegistrationStatus.CONFIRMED, reg.Status);

        reg.Cancel(evt, _t0.AddMinutes(30));

        Assert.Equal(EventRegistrationStatus.CANCELLED, reg.Status);
        Assert.Equal(_t0.AddMinutes(30), reg.CancelledAt);
    }

    [Fact(DisplayName = "FN-050-02-TC04: Hủy đăng ký đúng thời điểm sự kiện bắt đầu")]
    public void FN050_02_TC04_EventRegistration_Cancel_AtStart_Throws()
    {
        var (evt, reg) = OpenEventWithRegistration();

        Assert.Throws<EventStateException>(() => reg.Cancel(evt, evt.StartsAt));
        Assert.Equal(EventRegistrationStatus.CONFIRMED, reg.Status);
    }

    [Fact(DisplayName = "FN-050-02-TC05: Hủy lại đăng ký đã CANCELLED")]
    public void FN050_02_TC05_EventRegistration_Cancel_AlreadyCancelled_Throws()
    {
        var (evt, reg) = OpenEventWithRegistration();
        reg.Cancel(evt, _t0.AddMinutes(10));

        Assert.Throws<EventStateException>(() => reg.Cancel(evt, _t0.AddMinutes(20)));
        Assert.Equal(_t0.AddMinutes(10), reg.CancelledAt);
    }
}
