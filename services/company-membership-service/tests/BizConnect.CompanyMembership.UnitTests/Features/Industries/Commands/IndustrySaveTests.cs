using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Industries;
using BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustrySave;

namespace BizConnect.CompanyMembership.UnitTests.Features.Industries.Commands;

// FN-023-01 Look up, create and edit industries
public sealed class IndustrySaveTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();
    private readonly TestClock _clock = new();
    private IndustryCatalogActions Actions() => new(_store,_actor,_clock,_store);

    private Task<IndustryCatalogView> Save(Guid? id = null, string code = "it", string name = "Technology") =>
        new IndustrySaveCommandHandler(Actions(), _store, _actor, _clock).Handle(new(id, new() { Code = code, Name = name, Status = ActiveStatus.ACTIVE }), default);

    [Fact, UnitCase("FN-023-01", "UTCID01", "N", Pre = "SA manages industries", Input = "Create industry code 'it', name 'Technology'",
        Return = "Industry saved as IT / Technology", Exception = "None")]
    public async Task FN023_01_UTCID01_CreatesCanonicalIndustry()
    {
        var result = await Save();

        Assert.Equal(("IT", "Technology"), (result.Code, result.Name));
        Assert.Single(_store.Added);
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-023-01", "UTCID03", "A", Pre = "Industry IT exists", Input = "Change its code",
        Return = "No rename or save", Exception = "BusinessException:409")]
    public async Task FN023_01_UTCID03_CannotRenameIndustryCode()
    {
        var row = _store.Seed(TestData.Industry());

        await Expect.Failure(() => Save(row.IndustryId, "OTHER"), "INDUSTRY_CODE_IMMUTABLE", status: 409);
        Assert.Equal("IT", _store.Rows<Industry>().Single().Code);
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-023-01", "UTCID04", "A", Pre = "Industry IT exists", Input = "Create another industry with code 'it'",
        Return = "No second industry", Exception = "BusinessException:409 INDUSTRY_CODE_EXISTS")]
    public async Task FN023_01_UTCID04_DuplicateCodeIsRejected()
    {
        await Save();

        await Expect.Failure(() => Save(code: "it", name: "Information technology"), "INDUSTRY_CODE_EXISTS");
        Assert.Single(_store.Added);
    }
}
