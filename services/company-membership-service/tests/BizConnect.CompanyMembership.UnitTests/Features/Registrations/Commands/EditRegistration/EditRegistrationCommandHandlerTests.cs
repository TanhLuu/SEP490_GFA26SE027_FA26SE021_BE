using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Application.Features.Registrations.Commands.EditRegistration;

namespace BizConnect.CompanyMembership.UnitTests.Features.Registrations.Commands.EditRegistration;

/// <summary>
/// Draft or returned registrations can be corrected while the legal identity is pending verification. A changed tax ID needs a valid check digit; an unchanged stored tax ID is not revalidated.
/// </summary>
[Trait("Scope", "Core")]
public sealed class EditRegistrationCommandHandlerTests
{
    private readonly RegistrationWorld _w = new();

    private Task<RegistrationView> Edit(BusinessRegistration reg, RegistrationInput input) =>
        new EditRegistrationCommandHandler(_w.Actions(), _w.Store, _w.Clock, new FakeRegistrations(_w.Store)).Handle(new(reg.RegistrationId, input), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task UpdatesRegistrationAndCompanyFields()
    {
        var reg = _w.Seed(BusinessRegistrationStatus.DRAFT);
        var input = new RegistrationInput
        {
            Version = reg.Version,
            CompanyVersion = _w.Store.Rows<Company>().Single().Version,
            TaxId = "0101234565",
            LegalName = "Acme Global Co",
            DisplayName = "Acme Global",
            Email = "contact@acme.vn",
            Phone = "0901234567",
            Address = "123 Le Loi Street",
            FoundedDate = new DateOnly(2020, 1, 1),
            Description = "Leading provider of technology solutions in Vietnam"
        };

        var result = await Edit(reg, input);

        Assert.Equal("Acme Global Co", result.Company.LegalName);
        Assert.Equal("Acme Global", result.Company.DisplayName);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task LockedRegistrationCannotBeEdited()
    {
        var reg = _w.Seed(BusinessRegistrationStatus.APPROVED);
        var input = new RegistrationInput
        {
            Version = reg.Version,
            CompanyVersion = _w.Store.Rows<Company>().Single().Version,
            TaxId = "0101234567",
            LegalName = "Acme New",
            DisplayName = "Acme",
            Email = "contact@acme.vn",
            Phone = "0901234567",
            Address = "123 Le Loi Street",
            FoundedDate = new DateOnly(2020, 1, 1),
            Description = "Leading provider of technology solutions in Vietnam"
        };

        await Expect.Failure(() => Edit(reg, input), "REGISTRATION_NOT_EDITABLE");
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ChangedTaxIdMustHaveAValidCheckDigit()
    {
        var reg = _w.Seed(BusinessRegistrationStatus.DRAFT);

        await Expect.Failure(() => Edit(reg, Input(reg, "0101234567")), "COMPANY_TAX_ID_INVALID", 400);
        Assert.Equal(TestData.Company().TaxId, _w.Store.Rows<Company>().Single().TaxId);
        Assert.Equal(0, _w.Store.Saves);
    }

    private RegistrationInput Input(BusinessRegistration reg, string taxId) => new()
    {
        Version = reg.Version,
        CompanyVersion = _w.Store.Rows<Company>().Single().Version,
        TaxId = taxId,
        LegalName = "Acme Global Co",
        DisplayName = "Acme Global",
        Email = "contact@acme.vn",
        Phone = "0901234567",
        Address = "123 Le Loi Street",
        FoundedDate = new DateOnly(2020, 1, 1),
        Description = "Leading provider of technology solutions in Vietnam"
    };
}
