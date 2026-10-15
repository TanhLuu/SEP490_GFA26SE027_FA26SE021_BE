using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class AssociationKnowledgeTests
{
    private sealed class Client : IAiKnowledgeClient
    {
        public List<(Guid Tenant, Guid Document, int Version, bool Active)> Activations = [];
        public bool Fail;
        public bool FailActivation;
        public Task<KnowledgeIngestResult> UploadAsync(Guid t, Guid d, int v, string title, string filename, string type, Stream stream, CancellationToken ct) =>
            Fail ? throw new BusinessException(422, "AI_DOCUMENT_TEXT_NOT_FOUND") : Task.FromResult(new KnowledgeIngestResult(20, null, ".txt"));
        public Task SetActiveAsync(Guid t, Guid d, int v, bool active, CancellationToken ct)
        { Activations.Add((t, d, v, active)); if (FailActivation) throw new BusinessException(503, "AI_DOCUMENT_SYNC_UNAVAILABLE"); return Task.CompletedTask; }
    }
    [Fact] public async Task UploadLimitsComeFromConfig_ReplacementIncrementsVersion_AndDeactivateOnlyTargetsOwnedDocument()
    {
        var store = new MembershipBenefitTests.Store(); var client = new Client(); var tenant = Guid.NewGuid();
        store.Rows.Add(new KnowledgeDocumentCategory { Code = "CUSTOM_TYPE", Name = "Dynamic category", Status = ActiveStatus.ACTIVE });
        var service = new AssociationKnowledgeService(store, new MembershipBenefitTests.Actor(), client,
            new(40, 1, [".txt"], 100, TimeSpan.FromMinutes(3), 15), TimeProvider.System);
        Assert.Throws<BusinessException>(() => service.ValidateUpload("Doc", "CUSTOM_TYPE", "file.txt", 41));
        Assert.Throws<BusinessException>(() => service.ValidateUpload("Doc", "CUSTOM_TYPE", "file.pdf", 10));
        using var content = new MemoryStream([1]);
        var document = await service.UploadAsync(tenant, null, null, "Original", "CUSTOM_TYPE", "file.txt", "text/plain", 1, content, default);
        Assert.Equal("ACTIVE", document.Status); Assert.Equal(1, document.SourceVersion);
        await Assert.ThrowsAsync<BusinessException>(() => service.UploadAsync(tenant, null, null, "Other", "CUSTOM_TYPE", "file.txt", "text/plain", 1, content, default));
        var replaced = await service.UploadAsync(tenant, document.DocumentId, document.Version, "Updated", "CUSTOM_TYPE", "file.txt", "text/plain", 1, content, default);
        Assert.Equal(2, replaced.SourceVersion);
        await Assert.ThrowsAsync<BusinessException>(() => service.SetActiveAsync(Guid.NewGuid(), document.DocumentId, document.Version, false, default));
        await service.SetActiveAsync(tenant, document.DocumentId, document.Version, false, default);
        Assert.Equal((tenant, document.DocumentId, 2, false), Assert.Single(client.Activations));
        Assert.Equal("INACTIVE", document.Status);
    }
    [Fact] public async Task FailedUploadRetainsSafeMetadata_AndPolicyOverrideCanReturnToDatabaseDefault()
    {
        var store = new MembershipBenefitTests.Store(); var client = new Client { Fail = true }; var tenant = Guid.NewGuid();
        store.Rows.Add(new KnowledgeDocumentCategory { Code = "CUSTOM", Name = "Dynamic", Status = ActiveStatus.ACTIVE });
        store.Rows.Add(new AssociationAiPolicy { ScopeKey = "PLATFORM", Disclaimer = "Platform policy", NoEvidenceMessage = "Platform missing evidence" });
        var service = new AssociationKnowledgeService(store, new MembershipBenefitTests.Actor(), client,
            new(40, 2, [".txt"], 100, TimeSpan.FromMinutes(3), 15), TimeProvider.System);
        using var content = new MemoryStream([1]);
        await Assert.ThrowsAsync<BusinessException>(() => service.UploadAsync(tenant, null, null, "Doc", "CUSTOM", "file.txt", "text/plain", 1, content, default));
        var document = Assert.Single(store.Rows.OfType<AssociationKnowledgeDocument>());
        Assert.Equal("FAILED", document.Status); Assert.Equal("AI_DOCUMENT_TEXT_NOT_FOUND", document.FailureCode);
        Assert.True((await service.ResolvePolicyAsync(tenant, default)).Inherited);
        await service.SavePolicyAsync(tenant, new() { Disclaimer = "Tenant policy", NoEvidenceMessage = "Tenant missing evidence" }, default);
        Assert.Equal("Tenant policy", (await service.ResolvePolicyAsync(tenant, default)).Disclaimer);
        await service.ResetPolicyAsync(tenant, 0, default);
        Assert.Equal("Platform policy", (await service.ResolvePolicyAsync(tenant, default)).Disclaimer);
    }
    [Fact] public async Task DeactivatedDocumentCanBeReactivatedWithoutUploadingAnotherVersion()
    {
        var store = new MembershipBenefitTests.Store(); var client = new Client(); var tenant = Guid.NewGuid();
        var doc = new AssociationKnowledgeDocument { DocumentId = Guid.NewGuid(), TenantId = tenant, Status = "ACTIVE", SourceVersion = 3, CharacterCount = 20 };
        store.Rows.Add(doc);
        var service = new AssociationKnowledgeService(store, new MembershipBenefitTests.Actor(), client,
            new(40, 1, [".txt"], 100, TimeSpan.FromMinutes(3), 15), TimeProvider.System);
        await service.SetActiveAsync(tenant, doc.DocumentId, doc.Version, false, default);
        Assert.Equal("INACTIVE", doc.Status);
        await service.SetActiveAsync(tenant, doc.DocumentId, doc.Version, true, default);
        Assert.Equal("ACTIVE", doc.Status); Assert.Equal(3, doc.SourceVersion); Assert.Null(doc.FailureCode);
        Assert.Equal(new[] { false, true }, client.Activations.Select(x => x.Active));
    }
    [Theory] [InlineData(false)] [InlineData(true)]
    public async Task FailedActivationKeepsLastConfirmedStateAndCanBeRetried(bool active)
    {
        var store = new MembershipBenefitTests.Store(); var client = new Client { FailActivation = true }; var tenant = Guid.NewGuid();
        var previous = active ? "INACTIVE" : "ACTIVE";
        var doc = new AssociationKnowledgeDocument { DocumentId = Guid.NewGuid(), TenantId = tenant, Status = previous, SourceVersion = 2, CharacterCount = 20 };
        store.Rows.Add(doc);
        var service = new AssociationKnowledgeService(store, new MembershipBenefitTests.Actor(), client,
            new(40, 1, [".txt"], 100, TimeSpan.FromMinutes(3), 15), TimeProvider.System);
        await Assert.ThrowsAsync<BusinessException>(() => service.SetActiveAsync(tenant, doc.DocumentId, doc.Version, active, default));
        Assert.Equal(previous, doc.Status); Assert.Equal("AI_DOCUMENT_SYNC_UNAVAILABLE", doc.FailureCode);
        client.FailActivation = false;
        await service.SetActiveAsync(tenant, doc.DocumentId, doc.Version, active, default);
        Assert.Equal(active ? "ACTIVE" : "INACTIVE", doc.Status); Assert.Null(doc.FailureCode);
    }
    [Fact] public async Task ReactivationCannotExceedConfiguredActiveDocumentLimit()
    {
        var store = new MembershipBenefitTests.Store(); var client = new Client(); var tenant = Guid.NewGuid();
        var inactive = new AssociationKnowledgeDocument { DocumentId = Guid.NewGuid(), TenantId = tenant, Status = "INACTIVE", SourceVersion = 1 };
        store.Rows.AddRange([inactive, new AssociationKnowledgeDocument { TenantId = tenant, Status = "ACTIVE" }]);
        var service = new AssociationKnowledgeService(store, new MembershipBenefitTests.Actor(), client,
            new(40, 1, [".txt"], 100, TimeSpan.FromMinutes(3), 15), TimeProvider.System);
        var error = await Assert.ThrowsAsync<BusinessException>(() => service.SetActiveAsync(tenant, inactive.DocumentId, 0, true, default));
        Assert.Equal("KNOWLEDGE_DOCUMENT_LIMIT_REACHED", error.Code); Assert.Equal("INACTIVE", inactive.Status); Assert.Empty(client.Activations);
    }
    [Fact] public async Task AssociationPolicyChangesDoNotChangeSystemDefaultsOrOtherTenants()
    {
        var store = new MembershipBenefitTests.Store(); var tenant = Guid.NewGuid();
        var global = new AssociationAiPolicy { ScopeKey = "PLATFORM", Disclaimer = "Default", NoEvidenceMessage = "No evidence" };
        var other = new AssociationAiPolicy { ScopeKey = Guid.NewGuid().ToString("D"), TenantId = Guid.NewGuid(), Disclaimer = "Other" };
        store.Rows.AddRange([global, other]);
        var service = new AssociationKnowledgeService(store, new MembershipBenefitTests.Actor(), new Client(),
            new(40, 1, [".txt"], 100, TimeSpan.FromMinutes(3), 15), TimeProvider.System);
        await service.SavePolicyAsync(tenant, new() { Disclaimer = "Own", NoEvidenceMessage = "Own missing" }, default);
        Assert.Equal("Own", (await service.PolicyAsync(tenant, null, default)).Disclaimer);
        Assert.Equal("Default", global.Disclaimer); Assert.Equal("Other", other.Disclaimer);
    }
    private sealed class NonAssociationActor : IBusinessActor
    {
        public Guid AccountId => Guid.NewGuid();
        public Task ApplicantAsync(CancellationToken ct) => Task.CompletedTask;
        public Task SuperAdminAsync(CancellationToken ct) => Task.CompletedTask;
        public Task OwnerAsync(Guid id, CancellationToken ct) => Task.CompletedTask;
        public Task AssociationAsync(Guid id, CancellationToken ct) => throw new BusinessException(403, "SYSTEM_ROLE_SCOPE_REQUIRED");
    }
    [Fact] public async Task SuperAdminAuthorityDoesNotGrantKnowledgeAdministration()
    {
        var store = new MembershipBenefitTests.Store(); var tenant = Guid.NewGuid();
        var service = new AssociationKnowledgeService(store, new NonAssociationActor(), new Client(),
            new(40, 1, [".txt"], 100, TimeSpan.FromMinutes(3), 15), TimeProvider.System);
        Func<Task>[] actions = [
            async () => await service.CategoriesAsync(tenant, default),
            async () => await service.DocumentsAsync(tenant, default),
            async () => await service.LimitsAsync(tenant, default),
            async () => await service.PolicyAsync(tenant, null, default),
            async () => await service.SavePolicyAsync(tenant, new() { Disclaimer = "Forbidden" }, default),
            async () => await service.ResetPolicyAsync(tenant, 0, default),
            async () => await service.SetActiveAsync(tenant, Guid.NewGuid(), 0, true, default),
        ];
        foreach (var action in actions) Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(action)).Status);
        Assert.Empty(store.Rows);
    }

}
