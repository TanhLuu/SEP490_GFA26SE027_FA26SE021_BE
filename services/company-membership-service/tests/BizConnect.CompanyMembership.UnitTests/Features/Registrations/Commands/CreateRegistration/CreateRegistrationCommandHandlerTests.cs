using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Application.Features.Registrations.Commands.CreateRegistration;

namespace BizConnect.CompanyMembership.UnitTests.Features.Registrations.Commands.CreateRegistration;

/// <summary>
/// A company registration is created only once per applicant account and only with an issuable tax ID. The new company starts as PENDING_VERIFICATION with its registration in DRAFT.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CreateRegistrationCommandHandlerTests
{
    private readonly RegistrationWorld _w = new();
    private RegistrationInput Input(string description = "Updated company services", long? version = 2, string tax = "0101234565", string phone = "0901234567", Guid[]? industries = null) => new()
    {
        TaxId = tax,
        IndustryIds = industries,
        LegalName = "Hoa Binh Trading Company",
        DisplayName = "Hoa Binh Trading",
        Email = "office@example.com",
        Phone = phone,
        Address = "Hoa Binh",
        FoundedDate = new(2020, 1, 1),
        Description = description,
        Version = version,
        CompanyVersion = 3
    };

    private Task<RegistrationView> Create(RegistrationInput? input = null) =>
        new CreateRegistrationCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Store, _w.Queries()).Handle(new(input ?? Input()), default);

    [Trait("Type", "N")]
    [Theory]
    [InlineData("0101248141", "0101248141")]
    [InlineData("0101248141-001", "0101248141-001")]
    [InlineData(" 0101248141001 ", "0101248141-001")]
    [InlineData("0300588569999", "0300588569-999")]
    [InlineData(" 0300 588 569 ", "0300588569")]
    [InlineData("0300588569\t-001", "0300588569-001")]
    public async Task IssuableTaxIdIsStoredInCanonicalForm(string tax, string stored)
    {
        await Create(Input(tax: tax));

        Assert.Equal(stored, _w.Store.Rows<Company>().Single().TaxId);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task CompanyOwnerCannotRegisterAnotherCompany()
    {
        _w.Actor.OwnsCompany = true;

        await Expect.Failure(() => Create(), "ACCOUNT_ALREADY_OWNS_COMPANY");
        Assert.Empty(_w.Store.Rows<Company>());
        Assert.Equal(0, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task OneRegistrationPerAccount()
    {
        _w.Seed();

        await Expect.Failure(() => Create(), "REGISTRATION_ALREADY_EXISTS");
        Assert.Single(_w.Store.Rows<Company>());
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task MissingTaxIdIsReportedSeparatelyFromInvalidFormat()
    {
        await Expect.Failure(() => Create(Input(tax: "")), "COMPANY_TAX_ID_REQUIRED", 400);

        Assert.Empty(_w.Store.Rows<Company>());
        Assert.Equal(0, _w.Store.Saves);
    }
}
