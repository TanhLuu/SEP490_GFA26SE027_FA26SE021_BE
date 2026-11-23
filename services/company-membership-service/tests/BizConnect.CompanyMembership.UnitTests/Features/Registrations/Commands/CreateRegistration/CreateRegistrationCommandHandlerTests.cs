using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Application.Features.Registrations.Commands.CreateRegistration;

namespace BizConnect.CompanyMembership.UnitTests.Features.Registrations.Commands.CreateRegistration;

public sealed class CreateRegistrationCommandHandlerTests
{
    private readonly RegistrationWorld _w = new();
    private RegistrationInput Input(string description="Updated company services",long? version=2,string tax="0123456789",string phone="0901234567",Guid[]? industries=null) => new() { TaxId=tax,IndustryIds=industries,LegalName="Hoa Binh Trading Company",DisplayName="Hoa Binh Trading",Email="office@example.com",Phone=phone,Address="Hoa Binh",FoundedDate=new(2020,1,1),Description=description,Version=version,CompanyVersion=3 };

    private Task<RegistrationView> Create(RegistrationInput? input = null) =>
        new CreateRegistrationCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Store, _w.Queries()).Handle(new(input ?? Input()), default);

    [Fact]
    public async Task ShortDescriptionIsRejected()
    {
        await Expect.Failure(() => Create(Input("short")), "COMPANY_DESCRIPTION_INVALID");
        Assert.Empty(_w.Store.Rows<Company>());
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task CompanyOwnerCannotRegisterAnotherCompany()
    {
        _w.Actor.OwnsCompany = true;

        await Expect.Failure(() => Create(), "ACCOUNT_ALREADY_OWNS_COMPANY");
        Assert.Empty(_w.Store.Rows<Company>());
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task OneRegistrationPerAccount()
    {
        _w.Seed();

        await Expect.Failure(() => Create(), "REGISTRATION_ALREADY_EXISTS");
        Assert.Single(_w.Store.Rows<Company>());
    }

    [Fact]
    public async Task TaxIdMustBeUnique()
    {
        var other = TestData.Company();
        other.CompanyId = Guid.NewGuid();
        _w.Store.Seed(other);

        await Expect.Failure(() => Create(), "COMPANY_TAX_ID_IN_USE");
        Assert.Single(_w.Store.Rows<Company>());
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task TaxIdMustHaveTenDigits()
    {
        await Expect.Failure(() => Create(Input(tax: "012345678")), "COMPANY_TAX_ID_INVALID");
        Assert.Empty(_w.Store.Rows<Company>());
    }

    [Fact]
    public async Task PhoneMustStartWithZero()
    {
        await Expect.Failure(() => Create(Input(phone: "1901234567")), "COMPANY_PHONE_INVALID");
        Assert.Empty(_w.Store.Rows<Company>());
    }

    [Fact]
    public async Task TooManyIndustriesAreRejected()
    {
        await Expect.Failure(() => Create(Input(industries: Enumerable.Range(0, 21).Select(_ => Guid.NewGuid()).ToArray())), "INVALID_INDUSTRY_SELECTION");
        Assert.Equal(0, _w.Store.Saves);
    }
}
