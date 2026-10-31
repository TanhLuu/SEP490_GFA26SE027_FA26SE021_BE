using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

/// <summary>One shared catalog: the Super Admin chooses whether a type is shown to businesses, to associations, or both.</summary>
public partial class CompanyMembershipDomainTests
{
    private static (InMemoryCompanyStore Store, DocumentTypeCatalogService Service) AudienceFixture()
    {
        var store = new InMemoryCompanyStore();
        store.Add(new RegistrationDocumentType { DocumentTypeId = Guid.NewGuid(), Code = "BIZ_ONLY", Name = "Giấy chứng nhận ĐKDN",
            Status = ActiveStatus.ACTIVE, IsRequired = true, ForBusiness = true, Version = 1 });
        store.Add(new RegistrationDocumentType { DocumentTypeId = Guid.NewGuid(), Code = "ASSOC_ONLY", Name = "Quyết định thành lập hiệp hội",
            Status = ActiveStatus.ACTIVE, ForBusiness = false, ForAssociation = true, RequiredForAssociation = true, Version = 1 });
        store.Add(new RegistrationDocumentType { DocumentTypeId = Guid.NewGuid(), Code = "BOTH", Name = "Giấy ủy quyền",
            Status = ActiveStatus.ACTIVE, ForBusiness = true, ForAssociation = true, Version = 1 });
        store.Add(new RegistrationDocumentType { DocumentTypeId = Guid.NewGuid(), Code = "OFF", Name = "Giấy cũ",
            Status = ActiveStatus.INACTIVE, ForBusiness = false, ForAssociation = true, Version = 1 });
        return (store, new DocumentTypeCatalogService(store, new FakeBusinessActor { IsSuperAdmin = true }));
    }

    [Fact(DisplayName = "DOC-AUD-TC01: Hiệp hội chỉ thấy loại giấy tờ đang dùng và được chọn hiện cho hiệp hội")]
    public async Task Association_types_are_active_and_shown_to_associations()
    {
        var (_, service) = AudienceFixture();

        var types = await service.AssociationTypesAsync(CancellationToken.None);

        Assert.Equal(["ASSOC_ONLY", "BOTH"], types.Select(x => x.Code).ToArray());
        Assert.True(types[0].Required);
        Assert.False(types[1].Required);
    }

    [Fact(DisplayName = "DOC-AUD-TC02: Hồ sơ doanh nghiệp không nhận loại giấy tờ chỉ dành cho hiệp hội")]
    public async Task Business_flows_ignore_association_only_types()
    {
        var (store, _) = AudienceFixture();

        var checklist = await DocumentEvidence.ChecklistAsync(store, Guid.NewGuid(), CancellationToken.None);
        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            DocumentTypeCatalogService.RequireActiveAsync(store, "ASSOC_ONLY", CancellationToken.None));

        Assert.Equal(["BIZ_ONLY", "BOTH"], checklist.Types.Select(x => x.Code).Order().ToArray());
        Assert.Equal(["BIZ_ONLY"], checklist.MissingTypes.Select(x => x.Code).ToArray());
        Assert.Equal("DOCUMENT_TYPE_NOT_ACTIVE", ex.Code);
    }

    [Fact(DisplayName = "DOC-AUD-TC03: Tạo loại giấy tờ hiện cho hiệp hội và bắt buộc với hiệp hội")]
    public async Task Create_association_required_type()
    {
        var (_, service) = AudienceFixture();

        var created = await service.SaveAsync(null, new DocumentTypeInput { Name = "Điều lệ hiệp hội", Status = ActiveStatus.ACTIVE,
            ForBusiness = false, ForAssociation = true, RequiredForAssociation = true }, CancellationToken.None);

        Assert.False(created.ForBusiness);
        Assert.True(created.ForAssociation);
        Assert.True(created.RequiredForAssociation);
        Assert.False(created.IsRequired);
    }

    [Fact(DisplayName = "DOC-AUD-TC04: Loại giấy tờ đang dùng phải hiện cho ít nhất một đối tượng")]
    public async Task Active_type_needs_an_audience()
    {
        var (_, service) = AudienceFixture();

        var ex = await Assert.ThrowsAsync<BusinessException>(() => service.SaveAsync(null, new DocumentTypeInput { Name = "Không ai thấy",
            Status = ActiveStatus.ACTIVE, ForBusiness = false, ForAssociation = false }, CancellationToken.None));

        Assert.Equal("DOCUMENT_TYPE_AUDIENCE_REQUIRED", ex.Code);
    }

    [Theory(DisplayName = "DOC-AUD-TC05: Chỉ bắt buộc với đối tượng đang thấy loại giấy tờ")]
    [InlineData(true, false, false, true)]
    [InlineData(false, true, true, false)]
    public async Task Required_only_for_a_side_that_sees_the_type(bool forBusiness, bool required, bool forAssociation, bool requiredForAssociation)
    {
        var (_, service) = AudienceFixture();

        var ex = await Assert.ThrowsAsync<BusinessException>(() => service.SaveAsync(null, new DocumentTypeInput { Name = "Lệch đối tượng",
            Status = ActiveStatus.ACTIVE, ForBusiness = forBusiness, IsRequired = required, ForAssociation = forAssociation,
            RequiredForAssociation = requiredForAssociation }, CancellationToken.None));

        Assert.Equal("DOCUMENT_TYPE_REQUIRED_AUDIENCE_MISMATCH", ex.Code);
    }

    [Fact(DisplayName = "DOC-AUD-TC06: Không xóa loại giấy tờ bắt buộc với hiệp hội")]
    public async Task Required_for_association_is_protected()
    {
        var (store, service) = AudienceFixture();
        var type = (await store.ListAsync<RegistrationDocumentType>(x => x.Code == "ASSOC_ONLY", CancellationToken.None)).Single();

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            service.DeleteAsync(type.DocumentTypeId, new VersionCommand { Version = 1 }, CancellationToken.None));

        Assert.Equal("REQUIRED_DOCUMENT_TYPE_PROTECTED", ex.Code);
    }

    [Fact(DisplayName = "DOC-AUD-TC07: Bộ lọc đối tượng của danh mục chỉ nhận BUSINESS hoặc ASSOCIATION")]
    public async Task Super_admin_audience_filter_is_validated()
    {
        var (_, service) = AudienceFixture();

        var invalid = await Assert.ThrowsAsync<BusinessException>(() => service.ListAsync(null, null, 1, 20, CancellationToken.None, "OTHER"));
        await service.ListAsync(null, null, 1, 20, CancellationToken.None, "ASSOCIATION");

        Assert.Equal("INVALID_DOCUMENT_AUDIENCE", invalid.Code);
    }
}
