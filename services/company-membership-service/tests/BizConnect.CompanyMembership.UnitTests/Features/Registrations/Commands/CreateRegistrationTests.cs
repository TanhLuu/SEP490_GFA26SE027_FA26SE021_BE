using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Application.Features.Registrations.Commands.CreateRegistration;

namespace BizConnect.CompanyMembership.UnitTests.Features.Registrations.Commands;

// FN-019-01 Create, save and supplement registration applications
public sealed class CreateRegistrationTests
{
    private readonly RegistrationWorld _w = new();
    private RegistrationInput Input(string description="Updated company services",long? version=2,string tax="0123456789",string phone="0901234567",Guid[]? industries=null) => new() { TaxId=tax,IndustryIds=industries,LegalName="Hoa Binh Trading Company",DisplayName="Hoa Binh Trading",Email="office@example.com",Phone=phone,Address="Hoa Binh",FoundedDate=new(2020,1,1),Description=description,Version=version,CompanyVersion=3 };

    private Task<RegistrationView> Create(RegistrationInput? input = null) =>
        new CreateRegistrationCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Store, _w.Queries()).Handle(new(input ?? Input()), default);

    [Fact, UnitCase("FN-019-01", "UTCID09", "B", Pre = "Company description must be at least 10 characters", Input = "Register with description 'short'",
        Return = "No company created", Exception = "BusinessException 400 COMPANY_DESCRIPTION_INVALID")]
    public async Task FN019_01_UTCID09_ShortDescriptionIsRejected()
    {
        await Expect.Failure(() => Create(Input("short")), "COMPANY_DESCRIPTION_INVALID");
        Assert.Empty(_w.Store.Rows<Company>());
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-019-01", "UTCID05", "A", Pre = "Applicant already has a registration", Input = "Create a second registration",
        Return = "No second company", Exception = "BusinessException:409 REGISTRATION_ALREADY_EXISTS")]
    public async Task FN019_01_UTCID05_OneRegistrationPerAccount()
    {
        _w.Seed();

        await Expect.Failure(() => Create(), "REGISTRATION_ALREADY_EXISTS");
        Assert.Single(_w.Store.Rows<Company>());
    }

    [Fact, UnitCase("FN-019-01", "UTCID06", "A", Pre = "Another company already uses tax id 0123456789", Input = "Registration with tax id 0123456789",
        Return = "No company created", Exception = "BusinessException:409 COMPANY_TAX_ID_IN_USE")]
    public async Task FN019_01_UTCID06_TaxIdMustBeUnique()
    {
        var other = TestData.Company();
        other.CompanyId = Guid.NewGuid();
        _w.Store.Seed(other);

        await Expect.Failure(() => Create(), "COMPANY_TAX_ID_IN_USE");
        Assert.Single(_w.Store.Rows<Company>());
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-019-01", "UTCID07", "A", Pre = "Valid applicant", Input = "Tax id 012345678 (9 digits)",
        Return = "No company created", Exception = "BusinessException:400 COMPANY_TAX_ID_INVALID")]
    public async Task FN019_01_UTCID07_TaxIdMustHaveTenDigits()
    {
        await Expect.Failure(() => Create(Input(tax: "012345678")), "COMPANY_TAX_ID_INVALID");
        Assert.Empty(_w.Store.Rows<Company>());
    }

    [Fact, UnitCase("FN-019-01", "UTCID08", "A", Pre = "Valid applicant", Input = "Phone 1901234567 (does not start with 0)",
        Return = "No company created", Exception = "BusinessException:400 COMPANY_PHONE_INVALID")]
    public async Task FN019_01_UTCID08_PhoneMustStartWithZero()
    {
        await Expect.Failure(() => Create(Input(phone: "1901234567")), "COMPANY_PHONE_INVALID");
        Assert.Empty(_w.Store.Rows<Company>());
    }

    [Fact, UnitCase("FN-019-01", "UTCID10", "B", Pre = "At most 20 industries per company", Input = "21 industry ids",
        Return = "No company created", Exception = "BusinessException:400 INVALID_INDUSTRY_SELECTION")]
    public async Task FN019_01_UTCID10_TooManyIndustriesAreRejected()
    {
        await Expect.Failure(() => Create(Input(industries: Enumerable.Range(0, 21).Select(_ => Guid.NewGuid()).ToArray())), "INVALID_INDUSTRY_SELECTION");
        Assert.Equal(0, _w.Store.Saves);
    }
}
