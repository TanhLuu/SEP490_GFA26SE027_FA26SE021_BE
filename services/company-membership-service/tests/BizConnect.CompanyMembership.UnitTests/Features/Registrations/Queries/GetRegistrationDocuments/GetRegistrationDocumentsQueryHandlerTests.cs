using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationDocuments;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Registrations.Queries.GetRegistrationDocuments;

public sealed class GetRegistrationDocumentsQueryHandlerTests
{
    private readonly RegistrationWorld _world = new();

    private Task<IReadOnlyList<RegistrationDocumentView>> Handle(Guid registrationId, bool admin = false) =>
        new GetRegistrationDocumentsQueryHandler(_world.Actions(), _world.Store).Handle(new(registrationId, admin), default);

    [Fact]
    public async Task ReturnsRegistrationDocuments()
    {
        var reg = _world.Seed();
        _world.Store.Seed(TestData.DocumentType("BUSINESS_LICENSE"));
        _world.Store.Seed(new BusinessRegistrationDocument
        {
            DocumentId = Guid.NewGuid(),
            RegistrationId = reg.RegistrationId,
            DocumentType = "BUSINESS_LICENSE",
            FileName = "license.pdf",
            ObjectKey = "key1",
            ChecksumSha256 = new string('a', 64),
            ContentType = "application/pdf",
            UploadedAt = TestData.Now
        });

        var result = await Handle(reg.RegistrationId);

        Assert.Single(result);
    }

    [Fact]
    public async Task MissingRegistrationThrowsNotFound()
    {
        await Expect.Failure(() => Handle(Guid.NewGuid()), "REGISTRATION_NOT_FOUND");
    }
}
