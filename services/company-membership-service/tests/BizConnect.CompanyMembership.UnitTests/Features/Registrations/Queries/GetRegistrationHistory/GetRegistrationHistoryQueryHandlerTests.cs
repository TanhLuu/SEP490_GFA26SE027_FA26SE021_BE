using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationHistory;

namespace BizConnect.CompanyMembership.UnitTests.Features.Registrations.Queries.GetRegistrationHistory;

public sealed class GetRegistrationHistoryQueryHandlerTests
{
    private readonly RegistrationWorld _w = new();

    [Fact]
    public async Task ReturnsChronologicalAuditHistory()
    {
        var row = _w.Seed();
        _w.Store.Seed(new BusinessRegistrationHistory { HistoryId = Guid.NewGuid(), RegistrationId = row.RegistrationId, ToStatus = BusinessRegistrationStatus.SUBMITTED, ChangedAt = TestData.Now });

        var result = await new GetRegistrationHistoryQueryHandler(_w.Actions(), _w.Store).Handle(new(row.RegistrationId, false), default);

        Assert.Equal(BusinessRegistrationStatus.SUBMITTED, Assert.Single(result).ToStatus);
        Assert.Equal(0, _w.Store.Saves);
    }
}
