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
    private RegistrationInput Input(string description="Updated company services",long? version=2) => new() { TaxId="0123456789",LegalName="Hoa Binh Trading Company",DisplayName="Hoa Binh Trading",Email="office@example.com",Phone="0901234567",Address="Hoa Binh",FoundedDate=new(2020,1,1),Description=description,Version=version,CompanyVersion=3 };

    private Task<RegistrationView> Create(RegistrationInput? input = null) =>
        new CreateRegistrationCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Store, _w.Queries()).Handle(new(input ?? Input()), default);

    [Fact, UnitCase("FN-019-01", "UTCID05", "B", Pre = "Valid stored state", Input = "Description shorter than 10 characters",
        Return = "No company created", Exception = "BusinessException:400")]
    public async Task FN019_01_UTCID05_ShortDescriptionIsRejected()
    {
        await Expect.Failure(() => Create(Input("short")), "COMPANY_DESCRIPTION_INVALID");
        Assert.Empty(_w.Store.Rows<Company>());
        Assert.Equal(0, _w.Store.Saves);
    }
}
