using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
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
        public List<(Guid Tenant, Guid Document)> Purges = [];
        public bool FailPurge;
        public Action? DuringPurge;
        public Task PurgeAsync(Guid t, Guid d, CancellationToken ct)
        { Purges.Add((t, d)); DuringPurge?.Invoke(); if (FailPurge) throw new BusinessException(503, "AI_DOCUMENT_SYNC_UNAVAILABLE"); return Task.CompletedTask; }
    }
    [Fact] public async Task PermanentDeleteLeavesAnswerSourcesFirst_RemovesEverything_AndFreesAPlace()
    {
        var store = new MembershipBenefitTests.Store(); var client = new Client(); var tenant = Guid.NewGuid();
        var service = new AssociationKnowledgeService(store, new MembershipBenefitTests.Actor(), client,
            new(40, 1, [".txt"], 100, TimeSpan.FromMinutes(3), 15), TimeProvider.System);
        using var content = new MemoryStream([1]);
        var document = await service.UploadAsync(tenant, null, null, "Doc", "file.txt", "text/plain", 1, content, default);
        // While AI removes it, the document is no longer ACTIVE, so new questions cannot use it.
        KnowledgeDocumentStatus? statusDuringPurge = null;
        client.DuringPurge = () => statusDuringPurge = document.Status;
        await Assert.ThrowsAsync<BusinessException>(() => service.DeleteAsync(Guid.NewGuid(), document.DocumentId, document.Version, default));
        Assert.Empty(client.Purges);
        await service.DeleteAsync(tenant, document.DocumentId, document.Version, default);
        Assert.Equal(KnowledgeDocumentStatus.INACTIVE, statusDuringPurge);
        Assert.Equal((tenant, document.DocumentId), Assert.Single(client.Purges));
        Assert.Empty(store.Rows.OfType<AssociationKnowledgeDocument>());
        // The limit is 1: deleting freed the place for a new document.
        content.Position = 0;
        Assert.Equal(KnowledgeDocumentStatus.ACTIVE, (await service.UploadAsync(tenant, null, null, "Next", "file.txt", "text/plain", 1, content, default)).Status);
    }
    private sealed class Clock : TimeProvider { public DateTimeOffset Now = DateTimeOffset.UtcNow; public override DateTimeOffset GetUtcNow() => Now; }
    /// <summary>AI with the purge tombstone rule: a document purged once can never be written again.</summary>
    private sealed class TombstoneAi : IAiKnowledgeClient
    {
        public readonly HashSet<Guid> Stored = [], Purged = [];
        public readonly TaskCompletionSource Gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<KnowledgeIngestResult> UploadAsync(Guid t, Guid d, int v, string title, string filename, string type, Stream stream, CancellationToken ct)
        {
            Started.TrySetResult(); await Gate.Task;
            if (Purged.Contains(d)) throw new BusinessException(409, "AI_CONTEXT_VERSION_CONFLICT");
            Stored.Add(d); return new(20, 1, ".txt");
        }
        public Task SetActiveAsync(Guid t, Guid d, int v, bool active, CancellationToken ct) => Task.CompletedTask;
        public Task PurgeAsync(Guid t, Guid d, CancellationToken ct) { Stored.Remove(d); Purged.Add(d); return Task.CompletedTask; }
    }
    [Fact] public async Task DeleteDuringAFreshUploadIsRefused_AndAnExpiredUploadCannotWriteTheDocumentBack()
    {
        var store = new MembershipBenefitTests.Store(); var ai = new TombstoneAi(); var clock = new Clock(); var tenant = Guid.NewGuid();
        var service = new AssociationKnowledgeService(store, new MembershipBenefitTests.Actor(), ai,
            new(40, 1, [".txt"], 100, TimeSpan.FromMinutes(3), 15), clock);
        using var content = new MemoryStream([1]);
        var upload = service.UploadAsync(tenant, null, null, "Doc", "file.txt", "text/plain", 1, content, default);
        await ai.Started.Task;
        var row = Assert.Single(store.Rows.OfType<AssociationKnowledgeDocument>());
        Assert.Equal(KnowledgeDocumentStatus.PROCESSING, row.Status);
        // While the upload is within its processing lease, deletion waits for it.
        Assert.Equal("KNOWLEDGE_DOCUMENT_PROCESSING", (await Assert.ThrowsAsync<BusinessException>(() =>
            service.DeleteAsync(tenant, row.DocumentId, row.Version, default))).Code);
        // Past the lease the upload counts as stalled and the document can be deleted...
        clock.Now = clock.Now.AddMinutes(4);
        await service.DeleteAsync(tenant, row.DocumentId, row.Version, default);
        Assert.Empty(store.Rows.OfType<AssociationKnowledgeDocument>());
        // ...and when the stalled upload finally reaches AI, it cannot bring the document back anywhere.
        ai.Gate.SetResult();
        await Assert.ThrowsAsync<BusinessException>(() => upload);
        Assert.Empty(store.Rows.OfType<AssociationKnowledgeDocument>());
        Assert.DoesNotContain(row.DocumentId, ai.Stored);
    }
    [Fact] public async Task DeleteThatFailsToSaveAfterAiRemovalIsReportedIncomplete_AndRetryCompletes()
    {
        var store = new MembershipBenefitTests.Store(); var client = new Client(); var tenant = Guid.NewGuid();
        var doc = new AssociationKnowledgeDocument { DocumentId = Guid.NewGuid(), TenantId = tenant, Status = KnowledgeDocumentStatus.ACTIVE, SourceVersion = 1, CharacterCount = 20 };
        store.Rows.Add(doc);
        var service = new AssociationKnowledgeService(store, new MembershipBenefitTests.Actor(), client,
            new(40, 1, [".txt"], 100, TimeSpan.FromMinutes(3), 15), TimeProvider.System);
        store.FailNextRemove = true;
        var error = await Assert.ThrowsAsync<BusinessException>(() => service.DeleteAsync(tenant, doc.DocumentId, doc.Version, default));
        Assert.Equal(AssociationKnowledgeService.DeleteIncomplete, error.Code);
        // Never reported deleted: the row is still listed as pending deletion and out of the answer sources.
        Assert.Same(doc, Assert.Single(store.Rows.OfType<AssociationKnowledgeDocument>()));
        Assert.Equal(KnowledgeDocumentStatus.INACTIVE, doc.Status); Assert.Equal(AssociationKnowledgeService.DeletePending, doc.FailureCode);
        await service.DeleteAsync(tenant, doc.DocumentId, doc.Version, default);
        Assert.Empty(store.Rows.OfType<AssociationKnowledgeDocument>());
        Assert.Equal(2, client.Purges.Count);
    }
    [Fact] public async Task FailedPermanentDeleteIsReportedIncomplete_BlocksOtherChanges_AndCanBeRetried()
    {
        var store = new MembershipBenefitTests.Store(); var client = new Client { FailPurge = true }; var tenant = Guid.NewGuid();
        var doc = new AssociationKnowledgeDocument { DocumentId = Guid.NewGuid(), TenantId = tenant, Status = KnowledgeDocumentStatus.ACTIVE, SourceVersion = 2, CharacterCount = 20, OriginalFileContent = [1] };
        store.Rows.Add(doc);
        var service = new AssociationKnowledgeService(store, new MembershipBenefitTests.Actor(), client,
            new(40, 1, [".txt"], 100, TimeSpan.FromMinutes(3), 15), TimeProvider.System);
        var error = await Assert.ThrowsAsync<BusinessException>(() => service.DeleteAsync(tenant, doc.DocumentId, doc.Version, default));
        Assert.Equal(AssociationKnowledgeService.DeleteIncomplete, error.Code);
        Assert.Same(doc, Assert.Single(store.Rows.OfType<AssociationKnowledgeDocument>()));
        Assert.Equal(KnowledgeDocumentStatus.INACTIVE, doc.Status); Assert.Equal(AssociationKnowledgeService.DeleteIncomplete, doc.FailureCode);
        // Half-deleted documents cannot be reactivated or replaced; only the deletion can be retried.
        Assert.Equal("KNOWLEDGE_DOCUMENT_DELETING", (await Assert.ThrowsAsync<BusinessException>(() =>
            service.SetActiveAsync(tenant, doc.DocumentId, doc.Version, true, default))).Code);
        using var content = new MemoryStream([1]);
        Assert.Equal("KNOWLEDGE_DOCUMENT_DELETING", (await Assert.ThrowsAsync<BusinessException>(() =>
            service.UploadAsync(tenant, doc.DocumentId, doc.Version, "New", "file.txt", "text/plain", 1, content, default))).Code);
        client.FailPurge = false;
        await service.DeleteAsync(tenant, doc.DocumentId, doc.Version, default);
        Assert.Empty(store.Rows.OfType<AssociationKnowledgeDocument>());
        Assert.Equal(2, client.Purges.Count);
    }
    [Fact] public async Task UploadLimitsComeFromConfig_ReplacementIncrementsVersion_AndDeactivateOnlyTargetsOwnedDocument()
    {
        var store = new MembershipBenefitTests.Store(); var client = new Client(); var tenant = Guid.NewGuid();
        var service = new AssociationKnowledgeService(store, new MembershipBenefitTests.Actor(), client,
            new(40, 1, [".txt"], 100, TimeSpan.FromMinutes(3), 15), TimeProvider.System);
        Assert.Throws<BusinessException>(() => service.ValidateUpload("Doc", "file.txt", 41));
        Assert.Throws<BusinessException>(() => service.ValidateUpload("Doc", "file.pdf", 10));
        using var content = new MemoryStream([1]);
        var document = await service.UploadAsync(tenant, null, null, "Original", "file.txt", "text/plain", 1, content, default);
        Assert.Equal(KnowledgeDocumentStatus.ACTIVE, document.Status); Assert.Equal(1, document.SourceVersion);
        content.Position = 0;
        await Assert.ThrowsAsync<BusinessException>(() => service.UploadAsync(tenant, null, null, "Other", "file.txt", "text/plain", 1, content, default));
        content.Position = 0;
        var replaced = await service.UploadAsync(tenant, document.DocumentId, document.Version, "Updated", "file.txt", "text/plain", 1, content, default);
        Assert.Equal(2, replaced.SourceVersion);
        await Assert.ThrowsAsync<BusinessException>(() => service.SetActiveAsync(Guid.NewGuid(), document.DocumentId, document.Version, false, default));
        await service.SetActiveAsync(tenant, document.DocumentId, document.Version, false, default);
        Assert.Equal((tenant, document.DocumentId, 2, false), Assert.Single(client.Activations));
        Assert.Equal(KnowledgeDocumentStatus.INACTIVE, document.Status);
    }
    [Fact] public async Task FailedUploadRetainsSafeMetadata_AndPolicyOverrideCanReturnToDatabaseDefault()
    {
        var store = new MembershipBenefitTests.Store(); var client = new Client { Fail = true }; var tenant = Guid.NewGuid();
        store.Rows.Add(new AssociationAiPolicy { ScopeKey = "PLATFORM", Disclaimer = "Platform policy", NoEvidenceMessage = "Platform missing evidence" });
        var service = new AssociationKnowledgeService(store, new MembershipBenefitTests.Actor(), client,
            new(40, 2, [".txt"], 100, TimeSpan.FromMinutes(3), 15), TimeProvider.System);
        using var content = new MemoryStream([1]);
        await Assert.ThrowsAsync<BusinessException>(() => service.UploadAsync(tenant, null, null, "Doc", "file.txt", "text/plain", 1, content, default));
        var document = Assert.Single(store.Rows.OfType<AssociationKnowledgeDocument>());
        Assert.Equal(KnowledgeDocumentStatus.FAILED, document.Status); Assert.Equal("AI_DOCUMENT_TEXT_NOT_FOUND", document.FailureCode);
        Assert.True((await service.ResolvePolicyAsync(tenant, default)).Inherited);
        await service.SavePolicyAsync(tenant, new() { Disclaimer = "Tenant policy", NoEvidenceMessage = "Tenant missing evidence" }, default);
        Assert.Equal("Tenant policy", (await service.ResolvePolicyAsync(tenant, default)).Disclaimer);
        await service.ResetPolicyAsync(tenant, 0, default);
        Assert.Equal("Platform policy", (await service.ResolvePolicyAsync(tenant, default)).Disclaimer);
    }
    [Fact] public async Task DeactivatedDocumentCanBeReactivatedWithoutUploadingAnotherVersion()
    {
        var store = new MembershipBenefitTests.Store(); var client = new Client(); var tenant = Guid.NewGuid();
        var doc = new AssociationKnowledgeDocument { DocumentId = Guid.NewGuid(), TenantId = tenant, Status = KnowledgeDocumentStatus.ACTIVE, SourceVersion = 3, CharacterCount = 20 };
        store.Rows.Add(doc);
        var service = new AssociationKnowledgeService(store, new MembershipBenefitTests.Actor(), client,
            new(40, 1, [".txt"], 100, TimeSpan.FromMinutes(3), 15), TimeProvider.System);
        await service.SetActiveAsync(tenant, doc.DocumentId, doc.Version, false, default);
        Assert.Equal(KnowledgeDocumentStatus.INACTIVE, doc.Status);
        await service.SetActiveAsync(tenant, doc.DocumentId, doc.Version, true, default);
        Assert.Equal(KnowledgeDocumentStatus.ACTIVE, doc.Status); Assert.Equal(3, doc.SourceVersion); Assert.Null(doc.FailureCode);
        Assert.Equal(new[] { false, true }, client.Activations.Select(x => x.Active));
    }
    [Theory] [InlineData(false)] [InlineData(true)]
    public async Task FailedActivationKeepsLastConfirmedStateAndCanBeRetried(bool active)
    {
        var store = new MembershipBenefitTests.Store(); var client = new Client { FailActivation = true }; var tenant = Guid.NewGuid();
        var previous = active ? KnowledgeDocumentStatus.INACTIVE : KnowledgeDocumentStatus.ACTIVE;
        var doc = new AssociationKnowledgeDocument { DocumentId = Guid.NewGuid(), TenantId = tenant, Status = previous, SourceVersion = 2, CharacterCount = 20 };
        store.Rows.Add(doc);
        var service = new AssociationKnowledgeService(store, new MembershipBenefitTests.Actor(), client,
            new(40, 1, [".txt"], 100, TimeSpan.FromMinutes(3), 15), TimeProvider.System);
        await Assert.ThrowsAsync<BusinessException>(() => service.SetActiveAsync(tenant, doc.DocumentId, doc.Version, active, default));
        Assert.Equal(previous, doc.Status); Assert.Equal("AI_DOCUMENT_SYNC_UNAVAILABLE", doc.FailureCode);
        client.FailActivation = false;
        await service.SetActiveAsync(tenant, doc.DocumentId, doc.Version, active, default);
        Assert.Equal(active ? KnowledgeDocumentStatus.ACTIVE : KnowledgeDocumentStatus.INACTIVE, doc.Status); Assert.Null(doc.FailureCode);
    }
    [Fact] public async Task ReactivationDoesNotConsumeAnotherStoredDocumentSlot()
    {
        var store = new MembershipBenefitTests.Store(); var client = new Client(); var tenant = Guid.NewGuid();
        var inactive = new AssociationKnowledgeDocument { DocumentId = Guid.NewGuid(), TenantId = tenant, Status = KnowledgeDocumentStatus.INACTIVE, SourceVersion = 1 };
        store.Rows.AddRange([inactive, new AssociationKnowledgeDocument { TenantId = tenant, Status = KnowledgeDocumentStatus.ACTIVE }]);
        var service = new AssociationKnowledgeService(store, new MembershipBenefitTests.Actor(), client,
            new(40, 1, [".txt"], 100, TimeSpan.FromMinutes(3), 15), TimeProvider.System);
        await service.SetActiveAsync(tenant, inactive.DocumentId, 0, true, default);
        Assert.Equal(KnowledgeDocumentStatus.ACTIVE, inactive.Status); Assert.Single(client.Activations); Assert.Equal(2, store.Rows.Count);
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
    [Fact] public async Task FiftyStoredDocumentsCountInactiveAndFailed_ReplacementAndOtherTenantRemainAllowed()
    {
        var store = new MembershipBenefitTests.Store(); var client = new Client(); var tenant = Guid.NewGuid();
        var service = new AssociationKnowledgeService(store, new MembershipBenefitTests.Actor(), client,
            new(40, 50, [".txt", ".doc", ".docx"], 100, TimeSpan.FromMinutes(10), 100), TimeProvider.System);
        for (var index = 0; index < 50; index++)
        {
            using var content = new MemoryStream([1]);
            await service.UploadAsync(tenant, null, null, $"Document {index}", "file.txt", "text/plain", 1, content, default);
        }
        var first = store.Rows.OfType<AssociationKnowledgeDocument>().First();
        await service.SetActiveAsync(tenant, first.DocumentId, first.Version, false, default);
        using var extra = new MemoryStream([1]);
        Assert.Equal("KNOWLEDGE_DOCUMENT_LIMIT_REACHED", (await Assert.ThrowsAsync<BusinessException>(() =>
            service.UploadAsync(tenant, null, null, "Extra", "file.txt", "text/plain", 1, extra, default))).Code);
        extra.Position = 0;
        await service.UploadAsync(tenant, first.DocumentId, first.Version, "Replacement", "file.doc", "application/msword", 1, extra, default);
        Assert.Equal(50, store.Rows.OfType<AssociationKnowledgeDocument>().Count(x => x.TenantId == tenant));
        extra.Position = 0;
        await service.UploadAsync(Guid.NewGuid(), null, null, "Other tenant", "file.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", 1, extra, default);
        first.Status = KnowledgeDocumentStatus.FAILED; extra.Position = 0;
        await Assert.ThrowsAsync<BusinessException>(() => service.UploadAsync(tenant, null, null, "Still full", "file.txt", "text/plain", 1, extra, default));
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
            async () => await service.DocumentsAsync(tenant, default),
            async () => await service.DownloadAsync(tenant, Guid.NewGuid(), default),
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
