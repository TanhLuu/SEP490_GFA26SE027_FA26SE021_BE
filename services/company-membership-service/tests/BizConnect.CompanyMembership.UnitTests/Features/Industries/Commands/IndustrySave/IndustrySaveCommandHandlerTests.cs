using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Industries;
using BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustrySave;

namespace BizConnect.CompanyMembership.UnitTests.Features.Industries.Commands.IndustrySave;

public sealed class IndustrySaveCommandHandlerTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();
    private readonly TestClock _clock = new();
    private IndustryCatalogActions Actions() => new(_store,_actor,_clock,_store);

    private Task<IndustryCatalogView> Save(Guid? id = null, string code = "it", string name = "Technology") =>
        new IndustrySaveCommandHandler(Actions(), _store, _actor, _clock).Handle(new(id, new() { Code = code, Name = name, Status = ActiveStatus.ACTIVE }), default);

    [Fact]
    public async Task CreatesCanonicalIndustry()
    {
        var result = await Save();

        Assert.Equal(("IT", "Technology"), (result.Code, result.Name));
        Assert.Single(_store.Added);
        Assert.Equal(1, _store.Saves);
    }

    [Fact]
    public async Task CannotRenameIndustryCode()
    {
        var row = _store.Seed(TestData.Industry());

        await Expect.Failure(() => Save(row.IndustryId, "OTHER"), "INDUSTRY_CODE_IMMUTABLE", status: 409);
        Assert.Equal("IT", _store.Rows<Industry>().Single().Code);
        Assert.Equal(0, _store.Saves);
    }

    [Fact]
    public async Task DuplicateCodeIsRejected()
    {
        await Save();

        await Expect.Failure(() => Save(code: "it", name: "Information technology"), "INDUSTRY_CODE_EXISTS");
        Assert.Single(_store.Added);
    }
}
