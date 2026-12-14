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
    private RegistrationInput Input(string description="Updated company services",long? version=2,string tax="0101234565",string phone="0901234567",Guid[]? industries=null) => new() { TaxId=tax,IndustryIds=industries,LegalName="Hoa Binh Trading Company",DisplayName="Hoa Binh Trading",Email="office@example.com",Phone=phone,Address="Hoa Binh",FoundedDate=new(2020,1,1),Description=description,Version=version,CompanyVersion=3 };

    private Task<RegistrationView> Create(RegistrationInput? input = null) =>
        new CreateRegistrationCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Store, _w.Queries()).Handle(new(input ?? Input()), default);

    [Fact]
    public async Task ShortDescriptionIsRejected()
    {
        await Expect.Failure(() => Create(Input("short")), "COMPANY_DESCRIPTION_INVALID");
        Assert.Empty(_w.Store.Rows<Company>());
        Assert.Equal(0, _w.Store.Saves);
    }

    [Theory]
    [InlineData("0101248141", "0101248141")]
    [InlineData("0101248141-001", "0101248141-001")]
    [InlineData(" 0101248141001 ", "0101248141-001")]
    public async Task IssuableTaxIdIsStoredInCanonicalForm(string tax, string stored)
    {
        await Create(Input(tax: tax));

        Assert.Equal(stored, _w.Store.Rows<Company>().Single().TaxId);
    }

    [Theory]
    [InlineData("0101248142")] // wrong check digit
    [InlineData("0101248141-000")] // a dependent unit is numbered from 001
    [InlineData("010124814")]
    [InlineData("0101248141-01")]
    public async Task TaxIdTheAuthorityCannotIssueIsRejected(string tax)
    {
        await Expect.Failure(() => Create(Input(tax: tax)), "COMPANY_TAX_ID_INVALID", 400);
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
}
