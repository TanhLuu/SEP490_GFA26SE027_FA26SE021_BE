using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationHistory;

namespace BizConnect.CompanyMembership.UnitTests.Features.Registrations.Queries;

// FN-019-02 Submit, resubmit and track progress
public sealed class GetRegistrationHistoryTests
{
    private readonly RegistrationWorld _w = new();

    [Fact, UnitCase("FN-019-02", "UTCID02", "N", Pre = "Registration with one SUBMITTED history entry", Input = "View registration history",
        Return = "History entry returned", Exception = "None")]
    public async Task FN019_02_UTCID02_ReturnsChronologicalAuditHistory()
    {
        var row = _w.Seed();
        _w.Store.Seed(new BusinessRegistrationHistory { HistoryId = Guid.NewGuid(), RegistrationId = row.RegistrationId, ToStatus = BusinessRegistrationStatus.SUBMITTED, ChangedAt = TestData.Now });

        var result = await new GetRegistrationHistoryQueryHandler(_w.Actions(), _w.Store).Handle(new(row.RegistrationId, false), default);

        Assert.Equal(BusinessRegistrationStatus.SUBMITTED, Assert.Single(result).ToStatus);
        Assert.Equal(0, _w.Store.Saves);
    }
}
