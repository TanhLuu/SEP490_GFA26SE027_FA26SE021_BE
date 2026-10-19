using System.Linq.Expressions;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;
namespace BizConnect.CompanyMembership.UnitTests;
public sealed class DocumentTypeCatalogTests
{
    private readonly Store store = new(); private readonly Actor actor = new();
    private DocumentTypeCatalogService Catalog => new(store, actor);
    private static DocumentTypeInput Input(string name = "Giấy phép", ActiveStatus status = ActiveStatus.ACTIVE, long? version = null, bool? required = null) => new() { Name = name, Status = status, Version = version, IsRequired = required };
    [Theory][InlineData("list")][InlineData("create")][InlineData("update")][InlineData("delete")]
    public async Task OnlySaCanManageBeforeAnyStorageRead(string action) {
        actor.Sa = false;
        var error = await Assert.ThrowsAsync<BusinessException>(async () => {
            if(action=="list") await Catalog.ListAsync(null,null,1,20,default);
            else if(action=="delete") await Catalog.DeleteAsync(Guid.NewGuid(),new(){Version=0},default);
            else await Catalog.SaveAsync(action=="create"?null:Guid.NewGuid(),Input(),default);
        }); Assert.Equal(403,error.Status);Assert.Equal(0,store.Reads);Assert.Empty(store.Rows);
    }
    [Fact] public async Task CodesAreGeneratedAndNameStatusEditsKeepTheStableReference() {
        var type = await Catalog.SaveAsync(null, Input(" Giấy phép "),default); var code=type.Code;
        Assert.StartsWith("DOC_",code);Assert.Equal("Giấy phép",type.Name);
        Assert.Equal("DOCUMENT_TYPE_NAME_EXISTS",(await Assert.ThrowsAsync<BusinessException>(()=>Catalog.SaveAsync(null,Input("giấy phép"),default))).Code);
        await Catalog.SaveAsync(type.DocumentTypeId,Input("Giấy phép mới",ActiveStatus.INACTIVE,0),default);
        Assert.Equal(code,type.Code);Assert.Empty((await Catalog.ListAsync(null,ActiveStatus.ACTIVE,1,100,default)).Items);
        Assert.Equal("DOCUMENT_TYPE_NOT_ACTIVE",(await Assert.ThrowsAsync<BusinessException>(()=>DocumentTypeCatalogService.RequireActiveAsync(store,code,default))).Code);
        Assert.Equal(409,(await Assert.ThrowsAsync<BusinessException>(()=>Catalog.SaveAsync(type.DocumentTypeId,Input(version:0),default))).Status);
        await Catalog.SaveAsync(type.DocumentTypeId,Input(version:1),default);Assert.Single((await Catalog.ListAsync(null,ActiveStatus.ACTIVE,1,100,default)).Items);
        await Catalog.DeleteAsync(type.DocumentTypeId,new(){Version=2},default);Assert.Empty(store.Rows);
    }
    [Fact] public async Task MandatoryTypeCannotBeDisabledOrDeletedAndUsedOptionalTypeKeepsHistoricalName() {
        var mandatory = new RegistrationDocumentType { DocumentTypeId=Guid.NewGuid(),Code="LEGAL",Name="Giấy đăng ký",Status=ActiveStatus.ACTIVE,IsRequired=true };store.Add(mandatory);
        Assert.Equal("REQUIRED_DOCUMENT_TYPE_MUST_BE_ACTIVE",(await Assert.ThrowsAsync<BusinessException>(()=>Catalog.SaveAsync(mandatory.DocumentTypeId,Input(status:ActiveStatus.INACTIVE,version:0),default))).Code);
        Assert.Equal("REQUIRED_DOCUMENT_TYPE_PROTECTED",(await Assert.ThrowsAsync<BusinessException>(()=>Catalog.DeleteAsync(mandatory.DocumentTypeId,new(){Version=0},default))).Code);
        var optional=await Catalog.SaveAsync(null,Input(),default);var reg=Guid.NewGuid();store.Add(new BusinessRegistrationDocument {DocumentId=Guid.NewGuid(),RegistrationId=reg,DocumentType=optional.Code,FileName="proof.pdf"});
        Assert.Equal("DOCUMENT_TYPE_IN_USE",(await Assert.ThrowsAsync<BusinessException>(()=>Catalog.DeleteAsync(optional.DocumentTypeId,new(){Version=0},default))).Code);
        await Catalog.SaveAsync(optional.DocumentTypeId,Input("Giấy phép cập nhật",ActiveStatus.INACTIVE,0),default);
        var doc=Assert.Single(await RegistrationDocumentViews.ReadAsync(store,reg,default));Assert.Equal("Giấy phép cập nhật",doc.DocumentTypeName);Assert.False(doc.IsRequired);
    }
    [Fact] public async Task RequiredEvidenceUsesCatalogMetadataAndDoesNotAcceptAnUnknownCode() {
        var mandatory=new RegistrationDocumentType {DocumentTypeId=Guid.NewGuid(),Code="LEGAL_DYNAMIC",Name="Giấy đăng ký",Status=ActiveStatus.ACTIVE,IsRequired=true};store.Add(mandatory);
        var reg=Guid.NewGuid();Assert.Equal(400,(await Assert.ThrowsAsync<BusinessException>(()=>DocumentEvidence.RegistrationAsync(store,new Files(),reg,default))).Status);
        store.Add(new BusinessRegistrationDocument {RegistrationId=reg,DocumentType=mandatory.Code,FileName="legal.pdf"});
        await DocumentEvidence.RegistrationAsync(store,new Files(),reg,default);
        Assert.Equal(409,(await Assert.ThrowsAsync<BusinessException>(()=>DocumentTypeCatalogService.RequireActiveAsync(store,"FREE_TEXT",default))).Status);
    }
    [Fact] public async Task SaCanToggleAnyRequirementIncludingTheRegistrationCertificate() {
        var type=await Catalog.SaveAsync(null,Input(required:true),default);Assert.True(type.IsRequired);
        await Catalog.SaveAsync(type.DocumentTypeId,Input(version:0,required:false),default);Assert.False(type.IsRequired);
        await Catalog.SaveAsync(type.DocumentTypeId,Input(status:ActiveStatus.INACTIVE,version:1,required:false),default);
        Assert.Equal("REQUIRED_DOCUMENT_TYPE_MUST_BE_ACTIVE",(await Assert.ThrowsAsync<BusinessException>(()=>Catalog.SaveAsync(type.DocumentTypeId,Input(status:ActiveStatus.INACTIVE,version:2,required:true),default))).Code);
        var certificate=new RegistrationDocumentType{DocumentTypeId=Guid.NewGuid(),Code="BUSINESS_REGISTRATION_CERTIFICATE",Name="Giấy đăng ký",Status=ActiveStatus.ACTIVE,IsRequired=true};store.Add(certificate);
        await Catalog.SaveAsync(certificate.DocumentTypeId,Input("Giấy đăng ký",version:0,required:false),default);
        Assert.False(certificate.IsRequired);
        await Catalog.SaveAsync(certificate.DocumentTypeId,Input("Giấy đăng ký",status:ActiveStatus.INACTIVE,version:1,required:false),default);
        Assert.Equal(ActiveStatus.INACTIVE,certificate.Status);
    }
    [Fact] public async Task MultipleFilesOfOneTypeDoNotReplaceOtherRequiredTypesAndMissingNamesAreReturned() {
        var one=await Catalog.SaveAsync(null,Input("Loại một",required:true),default);
        var two=await Catalog.SaveAsync(null,Input("Loại hai",required:true),default);
        var three=await Catalog.SaveAsync(null,Input("Loại ba",required:true),default);
        var optional=await Catalog.SaveAsync(null,Input("Tùy chọn",required:false),default);
        var reg=Guid.NewGuid();
        foreach(var code in new[]{one.Code,one.Code,optional.Code})store.Add(new BusinessRegistrationDocument{RegistrationId=reg,DocumentType=code,FileName="file.pdf"});
        var checklist=await DocumentEvidence.ChecklistAsync(store,reg,default);Assert.False(checklist.IsComplete);Assert.Equal(2,checklist.MissingTypes.Count);
        Assert.Contains(checklist.MissingTypes,x=>x.Code==two.Code&&x.Name==two.Name);
        Assert.Equal("REGISTRATION_DOCUMENTS_REQUIRED",(await Assert.ThrowsAsync<BusinessException>(()=>DocumentEvidence.RegistrationAsync(store,new Files(),reg,default))).Code);
        foreach(var code in new[]{two.Code,three.Code})store.Add(new BusinessRegistrationDocument{RegistrationId=reg,DocumentType=code,FileName="file.pdf"});
        Assert.True((await DocumentEvidence.ChecklistAsync(store,reg,default)).IsComplete);
        await DocumentEvidence.RegistrationAsync(store,new Files(),reg,default);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task NoRequiredTypesAllowsEvidenceStepAndSubmission(bool optionalTypeExists) {
        if(optionalTypeExists) await Catalog.SaveAsync(null,Input(required:false),default);
        var reg=Guid.NewGuid();
        var checklist=await DocumentEvidence.ChecklistAsync(store,reg,default);
        Assert.True(checklist.IsComplete);Assert.Empty(checklist.MissingTypes);
        await DocumentEvidence.RegistrationAsync(store,new Files(),reg,default);
    }
    private sealed class Files : IDocumentStorage {
        public Task<DocumentDownload> ReadAsync(string kind,Guid id,string key,string checksum,string name,CancellationToken ct)=>Task.FromResult(new DocumentDownload([1],"application/pdf",name));
        public Task<StoredDocument> PutAsync(string kind,Guid id,Stream content,string contentType,CancellationToken ct)=>throw new NotSupportedException();
        public Task DeleteAsync(string kind,Guid id,string key,CancellationToken ct)=>Task.CompletedTask;
    }
    private sealed class Actor : IBusinessActor
    {
        public bool Sa = true;
        public Guid Tenant { get; } = Guid.NewGuid();
        public Guid AccountId { get; } = Guid.NewGuid();
        public Task ApplicantAsync(CancellationToken ct) => Task.CompletedTask;
        public Task SuperAdminAsync(CancellationToken ct) => Sa ? Task.CompletedTask : throw new BusinessException(403, "SUPER_ADMIN_REQUIRED");
        public Task OwnerAsync(Guid id, CancellationToken ct) => Task.CompletedTask;
        public Task AssociationAsync(Guid tenant, CancellationToken ct) => tenant == Tenant ? Task.CompletedTask : throw new BusinessException(403, "ASSOCIATION_ADMIN_REQUIRED");
    }
    private sealed class Store : ICompanyStore
    {
        public readonly List<object> Rows = [];
        public int Reads;
        public Task<T> SerializedAsync<T>(Guid key, Func<Task<T>> action, CancellationToken ct) => action();
        public Task<T?> FindAsync<T>(Expression<Func<T, bool>> p, CancellationToken ct) where T : class =>
            Read(Rows.OfType<T>().SingleOrDefault(p.Compile()));
        public Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> p, CancellationToken ct) where T : class =>
            Read<IReadOnlyList<T>>(Rows.OfType<T>().Where(p.Compile()).ToArray());
        public void Add<T>(T row) where T : class => Rows.Add(row);
        public void Remove<T>(T row) where T : class => Rows.Remove(row);
        public void Touch(IVersionedEntity row) => row.Version++;
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
        public Task<T> TransactionAsync<T>(Func<Task<T>> action, CancellationToken ct) => action();
        public Task<Membership?> LockMembershipAsync(Guid id, Guid tenant, CancellationToken ct) => FindAsync<Membership>(x => x.MembershipId == id && x.TenantId == tenant, ct);
        public Task<MembershipInvitation?> LockInvitationAsync(Guid id, Guid? tenant, Guid? company, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipInvitation>> InvitationsAsync(Guid? tenant, Guid? company, MembershipInvitationStatus? status, int p, int s, DateTimeOffset n, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<T>> PageAsync<T>(Expression<Func<T, bool>> p, Expression<Func<T, Guid>> order, int page, int size, CancellationToken ct) where T : class
        { var items = Rows.OfType<T>().Where(p.Compile()).OrderBy(order.Compile()).ToArray(); return Read(new MembershipPage<T>(items.Skip((page - 1) * size).Take(size).ToArray(), page, size, items.Length)); }
        public Task<RegistrationPage> RegistrationsAsync(BusinessRegistrationStatus? s, string? q, int p, int z, CancellationToken ct) => throw new NotImplementedException();
        public Task<MyRegistrationPage> MyRegistrationsAsync(Guid a, BusinessRegistrationStatus? s, int p, int z, CancellationToken ct) => throw new NotImplementedException();
        public Task<AdminCompanyPage> VerifiedCompaniesAsync(CompanyStatus? status, string? search, int page, int pageSize, CancellationToken ct)
        => throw new NotSupportedException();
        private Task<T> Read<T>(T value) { Reads++; return Task.FromResult(value); }
        public Task<IReadOnlyList<Industry>> IndustriesAsync(string? q, int p, int z, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipPackage>> PackagesAsync(Guid t, ActiveStatus? s, int p, int z, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipApplication>> ApplicationsAsync(Guid t, MembershipApplicationStatus? s, string? q, int p, int z, CancellationToken ct) => throw new NotImplementedException();
    }
}
