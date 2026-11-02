global using BizConnect.CompanyMembership.Application.Behaviors;
global using BizConnect.CompanyMembership.Application.Common;
global using BizConnect.CompanyMembership.Application.Features.AiAssistant;
global using BizConnect.CompanyMembership.Application.Features.AiAssistantAccount;
global using BizConnect.CompanyMembership.Application.Features.AiAssistantAccount.Commands.AccountFactsRead;
global using BizConnect.CompanyMembership.Application.Features.AiContext;
global using BizConnect.CompanyMembership.Application.Features.AiContext.Commands.SyncAiContext;
global using BizConnect.CompanyMembership.Application.Features.Applications;
global using BizConnect.CompanyMembership.Application.Features.Applications.Commands.ApplicationCreateDraftInTransaction;
global using BizConnect.CompanyMembership.Application.Features.Applications.Commands.ApplicationCreateSubmittedInTransaction;
global using BizConnect.CompanyMembership.Application.Features.Applications.Commands.ApproveApplication;
global using BizConnect.CompanyMembership.Application.Features.Applications.Commands.CreateApplication;
global using BizConnect.CompanyMembership.Application.Features.Applications.Commands.RejectApplication;
global using BizConnect.CompanyMembership.Application.Features.Applications.Commands.SubmitApplication;
global using BizConnect.CompanyMembership.Application.Features.Applications.Queries.ApplicationRelationships;
global using BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetApplication;
global using BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetTenantApplication;
global using BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListCompanyApplications;
global using BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListTenantApplications;
global using BizConnect.CompanyMembership.Application.Features.B2B;
global using BizConnect.CompanyMembership.Application.Features.B2B.Queries.GetB2BCompanyPage;
global using BizConnect.CompanyMembership.Application.Features.B2B.Queries.GetB2BCompanySnapshot;
global using BizConnect.CompanyMembership.Application.Features.Community;
global using BizConnect.CompanyMembership.Application.Features.Community.Queries.CommunityParticipantNames;
global using BizConnect.CompanyMembership.Application.Features.Community.Queries.GetCommunityEligibility;
global using BizConnect.CompanyMembership.Application.Features.Community.Queries.GetCommunityMembership;
global using BizConnect.CompanyMembership.Application.Features.Community.Queries.GetMemberOwnerAccounts;
global using BizConnect.CompanyMembership.Application.Features.Community.Queries.ValidateCommunityTargets;
global using BizConnect.CompanyMembership.Application.Features.Companies;
global using BizConnect.CompanyMembership.Application.Features.Companies.Commands.AssignCompanyIndustry;
global using BizConnect.CompanyMembership.Application.Features.Companies.Commands.ChangeCompanyStatus;
global using BizConnect.CompanyMembership.Application.Features.Companies.Commands.CompanyRestore;
global using BizConnect.CompanyMembership.Application.Features.Companies.Commands.CompanyRestoreLoaded;
global using BizConnect.CompanyMembership.Application.Features.Companies.Commands.CompanySuspend;
global using BizConnect.CompanyMembership.Application.Features.Companies.Commands.CompanySuspendLoaded;
global using BizConnect.CompanyMembership.Application.Features.Companies.Commands.UnassignCompanyIndustry;
global using BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdateCompanyProfile;
global using BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdatePublicProfileSettings;
global using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyProfile;
global using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetPublicCompanyProfile;
global using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetVerifiedCompany;
global using BizConnect.CompanyMembership.Application.Features.Companies.Queries.ListVerifiedCompanies;
global using BizConnect.CompanyMembership.Application.Features.Documents;
global using BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeAssociationTypes;
global using BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeDelete;
global using BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeSave;
global using BizConnect.CompanyMembership.Application.Features.Documents.Queries.DocumentTypeList;
global using BizConnect.CompanyMembership.Application.Features.Industries;
global using BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustryDelete;
global using BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustrySave;
global using BizConnect.CompanyMembership.Application.Features.Industries.Queries.IndustryGet;
global using BizConnect.CompanyMembership.Application.Features.Industries.Queries.IndustryList;
global using BizConnect.CompanyMembership.Application.Features.Industries.Queries.ListIndustries;
global using BizConnect.CompanyMembership.Application.Features.Insights;
global using BizConnect.CompanyMembership.Application.Features.Knowledge;
global using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeDelete;
global using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeResetPolicy;
global using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSavePolicy;
global using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSetActive;
global using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeUpload;
global using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeValidateUpload;
global using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDocuments;
global using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDownload;
global using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeLimits;
global using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgePolicy;
global using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeResolvePolicy;
global using BizConnect.CompanyMembership.Application.Features.MemberProfiles;
global using BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberGet;
global using BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberPackageHistory;
global using BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberViewDocument;
global using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
global using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceConsume;
global using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceRegisterExistingConcurrent;
global using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceRelease;
global using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceAssociationQuestionLimit;
global using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceFields;
global using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceQuestionLimit;
global using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceReadUsage;
global using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceUsage;
global using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
global using BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingIssuedHandle;
global using BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusActivateDeferred;
global using BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusActivateDeferredForMembership;
global using BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusAdvanceScheduled;
global using BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusHandleVerifiedBilling;
global using BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusReconcilePurchase;
global using BizConnect.CompanyMembership.Application.Features.MembershipBilling.Queries.BillingStatusPaidPending;
global using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
global using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SavePackage;
global using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SetPackageActive;
global using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetMembershipOptions;
global using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetPackage;
global using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.ListPackages;
global using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
global using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.AcceptInvitation;
global using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.CancelInvitation;
global using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.CreateInvitation;
global using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.DeclineInvitation;
global using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.ListCompanyInvitations;
global using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.ListTenantInvitations;
global using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.LookupCompanies;
global using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
global using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageActivateNow;
global using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageAssociationCancel;
global using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageCancel;
global using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageChangePlan;
global using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageExpireOverdue;
global using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackagePurchase;
global using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageReconcile;
global using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRenew;
global using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRetry;
global using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Queries.PackageHistory;
global using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Queries.PackageRenewalPreview;
global using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
global using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.DeletePromotion;
global using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.EndPromotion;
global using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.PromotionCreate;
global using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.PromotionHydrate;
global using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.PromotionUpdate;
global using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.SavePromotion;
global using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Queries.ListPromotions;
global using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Queries.PromotionApplicable;
global using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
global using BizConnect.CompanyMembership.Application.Features.MembershipQuota.Queries.QuotaEnsureAvailable;
global using BizConnect.CompanyMembership.Application.Features.MembershipReminders;
global using BizConnect.CompanyMembership.Application.Features.MembershipReminders.Commands.ReminderSave;
global using BizConnect.CompanyMembership.Application.Features.MembershipReminders.Queries.ReminderGet;
global using BizConnect.CompanyMembership.Application.Features.Memberships;
global using BizConnect.CompanyMembership.Application.Features.Memberships.Commands.LeaveCompanyMembership;
global using BizConnect.CompanyMembership.Application.Features.Memberships.Commands.MembershipLeave;
global using BizConnect.CompanyMembership.Application.Features.Memberships.Commands.MembershipRestore;
global using BizConnect.CompanyMembership.Application.Features.Memberships.Commands.TransitionMembership;
global using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayApplications;
global using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayInvitations;
global using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayMember;
global using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayMembers;
global using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetCompanyMembership;
global using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetMembershipHistory;
global using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetTenantMembership;
global using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListCompanyMemberships;
global using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListTenantMemberships;
global using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.MembershipOwnerHistory;
global using BizConnect.CompanyMembership.Application.Features.PublicLanding;
global using BizConnect.CompanyMembership.Application.Features.Registrations;
global using BizConnect.CompanyMembership.Application.Features.Registrations.Commands.CreateRegistration;
global using BizConnect.CompanyMembership.Application.Features.Registrations.Commands.EditRegistration;
global using BizConnect.CompanyMembership.Application.Features.Registrations.Commands.RegistrationAddDocument;
global using BizConnect.CompanyMembership.Application.Features.Registrations.Commands.TransitionRegistration;
global using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistration;
global using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationDocuments;
global using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationHistory;
global using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListMyRegistrations;
global using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListRegistrations;
global using BizConnect.CompanyMembership.Application.Features.Verification;
global using BizConnect.CompanyMembership.Application.Features.Verification.Commands.VerificationApprove;
global using BizConnect.CompanyMembership.Application.Features.Verification.Commands.VerificationReject;
global using BizConnect.CompanyMembership.Application.Features.Verification.Commands.VerificationStartReview;
global using BizConnect.CompanyMembership.Application.Features.Verification.Commands.VerificationWithdraw;
global using BizConnect.CompanyMembership.Application.IntegrationEvents;
global using MediatR;
global using BizConnect.CompanyMembership.Domain.Entities;
global using BizConnect.CompanyMembership.Domain.Enums;
global using System.Text.Json;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.IntegrationTests;
/// <summary>Test-only construction adapter. Every operation executes a production CQRS handler; no business implementation is copied here.</summary>
internal abstract class TestUseCases(Dictionary<string, object?> dependencies) : MediatR.ISender
{
    internal object? Find(string name, Type type, HashSet<TestUseCases>? seen = null)
    {
        seen ??= [];
        if (!seen.Add(this))
            return null;
        if (dependencies.TryGetValue(name, out var named) && named is not null && type.IsInstanceOfType(named))
            return named;
        foreach (var value in dependencies.Values)
            if (value is not null && value is not TestUseCases && type.IsInstanceOfType(value))
                return value;
        foreach (var value in dependencies.Values.OfType<TestUseCases>())
            if (value.Find(name, type, seen)is { } found)
                return found;
        return null;
    }

    private object Handle(object request, CancellationToken ct)
    {
        var handlerType = typeof(BizConnect.CompanyMembership.Application.DependencyInjection).Assembly.GetTypes().Single(t => !t.IsAbstract && t.GetInterfaces().Any(i => i.IsGenericType && (i.GetGenericTypeDefinition() == typeof(MediatR.IRequestHandler<, >) || i.GetGenericTypeDefinition() == typeof(MediatR.IRequestHandler<>)) && i.GetGenericArguments()[0] == request.GetType()));
        var ctor = handlerType.GetConstructors().Single();
        var args = ctor.GetParameters().Select(p => Find(p.Name!, p.ParameterType) ?? (p.Name == "mediator" ? this : p.HasDefaultValue ? p.DefaultValue : typeof(MediatR.ISender).IsAssignableFrom(p.ParameterType) ? this : throw new InvalidOperationException("Missing test dependency " + p.Name + ":" + p.ParameterType.Name))).ToArray();
        var handler = ctor.Invoke(args);
        try
        {
            return handlerType.GetMethod("Handle", [request.GetType(), typeof(CancellationToken)])!.Invoke(handler, [request, ct])!;
        }
        catch (System.Reflection.TargetInvocationException error)when (error.InnerException is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error.InnerException).Throw();
            throw;
        }
    }

    public Task<TResponse> Send<TResponse>(MediatR.IRequest<TResponse> request, CancellationToken cancellationToken = default) => (Task<TResponse>)Handle(request, cancellationToken);
    public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default)
        where TRequest : MediatR.IRequest => (Task)Handle(request, cancellationToken);
    public async Task<object?> Send(object request, CancellationToken cancellationToken = default)
    {
        var task = (Task)Handle(request, cancellationToken);
        await task;
        return task.GetType().GetProperty("Result")?.GetValue(task);
    }

    public IAsyncEnumerable<TResponse> CreateStream<TResponse>(MediatR.IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
}

internal sealed class AiContextSync(IAiMembershipSnapshotSource source, IAiMembershipProjectionClient client) : TestUseCases(new Dictionary<string, object?> { { "source", source }, { "client", client } })
{
    public Task<AiContextSyncResult> RunAsync(Guid tenant, int page, int size, int maxPages, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.AiContext.Commands.SyncAiContext.SyncAiContextCommand(tenant, page, size, maxPages), ct);
}

internal sealed class AssociationKnowledgeService(ICompanyDataStore store, IBusinessActor actor, IAiKnowledgeClient client, AssociationKnowledgeOptions options, TimeProvider clock) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "client", client }, { "options", options }, { "clock", clock } })
{
    public Task<AiPolicyView> ResolvePolicyAsync(Guid? tenant, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeResolvePolicy.KnowledgeResolvePolicyQuery(tenant), ct);
    public Task<AiPolicyView> PolicyAsync(Guid tenant, Guid? company, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgePolicy.KnowledgePolicyQuery(tenant, company), ct);
    public Task<AiPolicyView> SavePolicyAsync(Guid tenant, AiPolicyInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSavePolicy.KnowledgeSavePolicyCommand(tenant, input), ct);
    public Task<bool> ResetPolicyAsync(Guid tenant, long version, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeResetPolicy.KnowledgeResetPolicyCommand(tenant, version), ct);
    public Task<object> LimitsAsync(Guid tenant, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeLimits.KnowledgeLimitsQuery(tenant), ct);
    public Task<IReadOnlyList<KnowledgeDocumentView>> DocumentsAsync(Guid tenant, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDocuments.KnowledgeDocumentsQuery(tenant), ct);
    public Task<KnowledgeFileDownload> DownloadAsync(Guid tenant, Guid document, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDownload.KnowledgeDownloadQuery(tenant, document), ct);
    public void ValidateUpload(string title, string filename, long bytes) => Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeValidateUpload.KnowledgeValidateUploadCommand(title, filename, bytes), default).GetAwaiter().GetResult();
    public Task<AssociationKnowledgeDocument> UploadAsync(Guid tenant, Guid? document, long? version, string title, string filename, string contentType, long bytes, Stream stream, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeUpload.KnowledgeUploadCommand(tenant, document, version, title, filename, contentType, bytes, stream), ct);
    public Task<AssociationKnowledgeDocument> SetActiveAsync(Guid tenant, Guid document, long version, bool active, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSetActive.KnowledgeSetActiveCommand(tenant, document, version, active), ct);
    public Task DeleteAsync(Guid tenant, Guid document, long version, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeDelete.KnowledgeDeleteCommand(tenant, document, version), ct);
    public static Task<AiPolicyView> ResolvePolicyAsync(ICompanyDataStore store, Guid? tenant, CancellationToken ct) => AssociationKnowledgeContext.ResolvePolicyAsync(store, tenant, ct);
    public static string DeletePending => AssociationKnowledgeContext.DeletePending;
    public static string DeleteIncomplete => AssociationKnowledgeContext.DeleteIncomplete;
}

internal sealed class BillingInvoiceIssuedHandler(ICompanyDataStore store, IBillingMembershipFeeClient billing, TimeProvider clock) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "billing", billing }, { "clock", clock } })
{
    public Task<BillingEventResult> HandleAsync(BillingInvoiceEvent message, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingIssuedHandle.BillingIssuedHandleCommand(message), ct);
    public static string EventType => BillingInvoiceIssuedHandlerContext.EventType;
}

internal sealed class BillingInvoiceStatusHandler(ICompanyDataStore store, TimeProvider clock, IBillingMembershipFeeClient billing) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "clock", clock }, { "billing", billing } })
{
    public Task<BillingEventResult> HandleVerifiedBillingAsync(BillingInvoiceEvent message, CancellationToken ct, int? expectedRetryCount = null) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusHandleVerifiedBilling.BillingStatusHandleVerifiedBillingCommand(message, expectedRetryCount), ct);
    public Task ReconcilePurchaseAsync(Guid subscriptionId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusReconcilePurchase.BillingStatusReconcilePurchaseCommand(subscriptionId), ct);
    public Task<int> ActivateDeferredAsync(Guid companyId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusActivateDeferred.BillingStatusActivateDeferredCommand(companyId), ct);
    public Task<IReadOnlyList<MembershipPackageSubscription>> PaidPendingAsync(Membership member, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipBilling.Queries.BillingStatusPaidPending.BillingStatusPaidPendingQuery(member), ct);
    public Task<int> ActivateDeferredAsync(Membership member, IReadOnlyList<MembershipPackageSubscription> paid, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusActivateDeferredForMembership.BillingStatusActivateDeferredForMembershipCommand(member, paid), ct);
    public Task<bool> AdvanceScheduledAsync(Guid membershipId, Guid tenantId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusAdvanceScheduled.BillingStatusAdvanceScheduledCommand(membershipId, tenantId), ct);
}

internal sealed class CompanyProfileService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyRepresentativeLookup? representatives = null) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "representatives", representatives } })
{
    public Task<OwnerProfile> GetAsync(Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyProfile.GetCompanyProfileQuery(id), ct);
    public Task<AdminCompanyPage> AdminListAsync(CompanyStatus? status, string? search, int page, int pageSize, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Companies.Queries.ListVerifiedCompanies.ListVerifiedCompaniesQuery(status, search, page, pageSize), ct);
    public Task<AdminCompanyDetail> AdminGetAsync(Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetVerifiedCompany.GetVerifiedCompanyQuery(id), ct);
    public Task<PublicProfile> PublicAsync(Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetPublicCompanyProfile.GetPublicCompanyProfileQuery(id), ct);
    public Task<Company> UpdatePublicSettingsAsync(Guid id, PublicProfileSettingsInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdatePublicProfileSettings.UpdatePublicProfileSettingsCommand(id, input), ct);
    public Task<Company> UpdateAsync(Guid id, ProfileInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdateCompanyProfile.UpdateCompanyProfileCommand(id, input), ct);
    public Task<CompanyIndustry> IndustryAsync(Guid companyId, Guid industryId, VersionCommand input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Companies.Commands.AssignCompanyIndustry.AssignCompanyIndustryCommand(companyId, industryId, input), ct);
    public Task<bool> UnassignIndustryAsync(Guid companyId, Guid industryId, VersionCommand input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Companies.Commands.UnassignCompanyIndustry.UnassignCompanyIndustryCommand(companyId, industryId, input), ct);
    public Task<IReadOnlyList<Industry>> IndustriesAsync(string? search, int page, int pageSize, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Industries.Queries.ListIndustries.ListIndustriesQuery(search, page, pageSize), ct);
}

internal sealed class CompanySuspensionService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, BillingInvoiceStatusHandler billing) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "billing", billing } })
{
    public Task<Company> SuspendAsync(Guid companyId, CompanyStatusInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Companies.Commands.CompanySuspend.CompanySuspendCommand(companyId, input), ct);
    public Task<Company> RestoreAsync(Guid companyId, CompanyStatusInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Companies.Commands.CompanyRestore.CompanyRestoreCommand(companyId, input), ct);
    public void SuspendLoaded(Company company, string reason) => Send(new BizConnect.CompanyMembership.Application.Features.Companies.Commands.CompanySuspendLoaded.CompanySuspendLoadedCommand(company, reason), default).GetAwaiter().GetResult();
    public Task RestoreLoadedAsync(Company company, string reason, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Companies.Commands.CompanyRestoreLoaded.CompanyRestoreLoadedCommand(company, reason), ct);
}

internal sealed class CompanyVerificationService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, CompanySuspensionService suspensions) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "storage", storage }, { "suspensions", suspensions } })
{
    public Task<VerificationCaseView> CreateChangeRequestAsync(Guid companyId, ChangeRequestInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Commands.CreateChangeRequest.CreateChangeRequestCommand(companyId, input), ct);
    public Task<VerificationCaseView> UpdateChangeRequestAsync(Guid companyId, Guid caseId, ChangeRequestUpdateInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Commands.UpdateChangeRequest.UpdateChangeRequestCommand(companyId, caseId, input), ct);
    public Task<CompanyVerificationDocument> UploadAsync(Guid companyId, Guid caseId, long? version, string documentType, string fileName, string contentType, Stream content, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Commands.UploadVerificationDocument.UploadVerificationDocumentCommand(companyId, caseId, version, documentType, fileName, contentType, content), ct);
    public Task DeleteDocumentAsync(Guid companyId, Guid caseId, Guid documentId, VersionCommand input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Commands.DeleteVerificationDocument.DeleteVerificationDocumentCommand(companyId, caseId, documentId, input), ct);
    public Task<VerificationCaseView> SubmitAsync(Guid companyId, Guid caseId, VersionCommand input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Commands.SubmitVerificationCase.SubmitVerificationCaseCommand(companyId, caseId, input), ct);
    public Task<VerificationCaseView> CancelAsync(Guid companyId, Guid caseId, VersionCommand input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Commands.CancelChangeRequest.CancelChangeRequestCommand(companyId, caseId, input), ct);
    public Task<VerificationCaseView> RecallAsync(Guid companyId, Guid caseId, VersionCommand input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Commands.RecallChangeRequest.RecallChangeRequestCommand(companyId, caseId, input), ct);
    public Task<IReadOnlyList<VerificationCaseView>> MineAsync(Guid companyId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListMyVerificationCases.ListMyVerificationCasesQuery(companyId), ct);
    public Task<VerificationCaseView> GetMineAsync(Guid companyId, Guid caseId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Queries.GetMyVerificationCase.GetMyVerificationCaseQuery(companyId, caseId), ct);
    public Task<DocumentDownload> DownloadAsync(Guid caseId, Guid documentId, Guid? ownerCompanyId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Queries.DownloadVerificationDocument.DownloadVerificationDocumentQuery(caseId, documentId, ownerCompanyId), ct);
    public Task<IReadOnlyList<DocumentTypeRequirement>> ChangeDocumentTypesAsync(Guid companyId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListChangeDocumentTypes.ListChangeDocumentTypesQuery(companyId), ct);
    public Task<IReadOnlyList<ProfileChangeView>> ProfileChangesAsync(Guid companyId, bool admin, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListProfileChanges.ListProfileChangesQuery(companyId, admin), ct);
    public Task<VerificationCaseView> OpenReverificationAsync(Guid companyId, ReverificationInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Commands.OpenReverification.OpenReverificationCommand(companyId, input), ct);
    public Task<VerificationCasePage> ListAsync(VerificationCaseKind? kind, VerificationCaseStatus? status, bool overdue, string? search, int page, int pageSize, CancellationToken ct, Guid? companyId = null, bool review = false) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListVerificationCases.ListVerificationCasesQuery(kind, status, overdue, search, page, pageSize, companyId, review), ct);
    public Task<VerificationQueueCounts> CountsAsync(CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Queries.CountVerificationCases.CountVerificationCasesQuery(), ct);
    public Task<VerificationCaseView> GetAsync(Guid caseId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Queries.GetVerificationCase.GetVerificationCaseQuery(caseId), ct);
    public Task<VerificationCaseView> StartReviewAsync(Guid caseId, VersionCommand input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Commands.VerificationStartReview.VerificationStartReviewCommand(caseId, input), ct);
    public Task<VerificationCaseView> RequestMoreInfoAsync(Guid caseId, VerificationMoreInfoInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Commands.RequestVerificationInfo.RequestVerificationInfoCommand(caseId, input), ct);
    public Task<VerificationCaseView> ApproveAsync(Guid caseId, VerificationDecisionInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Commands.VerificationApprove.VerificationApproveCommand(caseId, input), ct);
    public Task<VerificationCaseView> RejectAsync(Guid caseId, VerificationDecisionInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Commands.VerificationReject.VerificationRejectCommand(caseId, input), ct);
    public Task<VerificationCaseView> WithdrawAsync(Guid caseId, VerificationDecisionInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Commands.VerificationWithdraw.VerificationWithdrawCommand(caseId, input), ct);
}

internal sealed class DocumentTypeCatalogService(ICompanyDataStore store, IBusinessActor actor, BizConnect.Caching.IReadCache? cache = null) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "cache", cache } })
{
    public Task<MembershipPage<RegistrationDocumentType>> ListAsync(string? search, ActiveStatus? status, int page, int size, CancellationToken ct, string? audience = null) => Send(new BizConnect.CompanyMembership.Application.Features.Documents.Queries.DocumentTypeList.DocumentTypeListQuery(search, status, page, size, audience), ct);
    public Task<IReadOnlyList<AssociationDocumentType>> AssociationTypesAsync(CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeAssociationTypes.DocumentTypeAssociationTypesCommand(), ct);
    public Task<RegistrationDocumentType> SaveAsync(Guid? id, DocumentTypeInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeSave.DocumentTypeSaveCommand(id, input), ct);
    public Task DeleteAsync(Guid id, VersionCommand input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeDelete.DocumentTypeDeleteCommand(id, input), ct);
    public static Guid LockId => DocumentTypeCatalogContext.LockId;

    public static Task<RegistrationDocumentType> RequireActiveAsync(ICompanyDataStore store, string code, CancellationToken ct) => DocumentTypeCatalogContext.RequireActiveAsync(store, code, ct);
}

internal sealed class IndustryCatalogService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, BizConnect.Caching.IReadCache? cache = null) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "cache", cache } })
{
    public Task<MembershipPage<Industry>> ListAsync(string? search, ActiveStatus? status, int page, int pageSize, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Industries.Queries.IndustryList.IndustryListQuery(search, status, page, pageSize), ct);
    public Task<Industry> GetAsync(Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Industries.Queries.IndustryGet.IndustryGetQuery(id), ct);
    public Task<Industry> SaveAsync(Guid? id, IndustryCatalogInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustrySave.IndustrySaveCommand(id, input), ct);
    public Task DeleteAsync(Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustryDelete.IndustryDeleteCommand(id), ct);
    public static Guid LockId => IndustryCatalogContext.LockId;
}

internal sealed class MemberProfileService(ICompanyDataStore store, IBusinessActor actor, ICompanyOwnerLookup owners, IDocumentStorage storage) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "owners", owners }, { "storage", storage } })
{
    public Task<MemberProfile> GetAsync(Guid tenant, Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberGet.MemberGetQuery(tenant, id), ct);
    public Task<IReadOnlyList<MemberPackageTerm>> PackageHistoryAsync(Guid tenant, Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberPackageHistory.MemberPackageHistoryQuery(tenant, id), ct);
    public Task<DocumentDownload> ViewDocumentAsync(Guid tenant, Guid id, Guid documentId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberViewDocument.MemberViewDocumentQuery(tenant, id, documentId), ct);
}

internal sealed class MembershipAllowanceService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenants, IPlatformMembershipQuota? platformQuota = null, IAiAssistantClient? assistant = null) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "tenants", tenants }, { "platformQuota", platformQuota }, { "assistant", assistant } })
{
    public Task<IReadOnlyList<AllowanceField>> FieldsAsync(CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceFields.AllowanceFieldsQuery(), ct);
    public Task<long> QuestionLimitAsync(Guid tenant, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceQuestionLimit.AllowanceQuestionLimitQuery(tenant), ct);
    public Task<long> AssociationQuestionLimitAsync(Guid tenant, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceAssociationQuestionLimit.AllowanceAssociationQuestionLimitQuery(tenant), ct);
    public Task<AllowanceDecision> ConsumeAsync(AllowanceConsumeInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceConsume.AllowanceConsumeCommand(input), ct);
    public Task<int> RegisterExistingConcurrentAsync(AllowanceBaselineInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceRegisterExistingConcurrent.AllowanceRegisterExistingConcurrentCommand(input), ct);
    public Task<AllowanceDecision> ReleaseAsync(AllowanceConsumeInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceRelease.AllowanceReleaseCommand(input), ct);
    public Task<MembershipAllowancesView> UsageAsync(Guid tenant, Guid company, bool association, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceUsage.AllowanceUsageQuery(tenant, company, association), ct);
    public Task<MembershipAllowancesView> ReadUsageAsync(Guid tenant, Guid company, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceReadUsage.AllowanceReadUsageQuery(tenant, company), ct);
}

internal sealed class MembershipApplicationService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation, IDocumentStorage storage) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "tenantValidation", tenantValidation }, { "storage", storage } })
{
    public Task<MembershipApplicationView> CreateAsync(Guid companyId, ApplicationCreateInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Applications.Commands.CreateApplication.CreateApplicationCommand(companyId, input), ct);
    public Task<MembershipApplicationView> CreateDraftInTransactionAsync(Company company, Guid tenantId, Guid? invitationId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Applications.Commands.ApplicationCreateDraftInTransaction.ApplicationCreateDraftInTransactionCommand(company, tenantId, invitationId), ct);
    public Task<MembershipApplicationView> CreateSubmittedInTransactionAsync(Company company, Guid tenantId, Guid invitationId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Applications.Commands.ApplicationCreateSubmittedInTransaction.ApplicationCreateSubmittedInTransactionCommand(company, tenantId, invitationId), ct);
    public Task<IReadOnlyList<AssociationRelationship>> RelationshipsAsync(Guid companyId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Applications.Queries.ApplicationRelationships.ApplicationRelationshipsQuery(companyId), ct);
    public Task<MembershipApplicationView> GetAsync(Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetApplication.GetApplicationQuery(id), ct);
    public Task<MembershipApplicationView> ReviewAsync(Guid tenantId, Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetTenantApplication.GetTenantApplicationQuery(tenantId, id), ct);
    public Task<MembershipPage<MembershipApplication>> ListOwnedAsync(Guid companyId, MembershipApplicationStatus? status, int page, int size, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListCompanyApplications.ListCompanyApplicationsQuery(companyId, status, page, size), ct);
    public Task<MembershipPage<MembershipApplication>> ListAsync(Guid tenantId, MembershipApplicationStatus? status, string? search, int page, int size, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListTenantApplications.ListTenantApplicationsQuery(tenantId, status, search, page, size), ct);
    public Task<MembershipApplicationView> SubmitAsync(Guid id, VersionCommand input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Applications.Commands.SubmitApplication.SubmitApplicationCommand(id, input), ct);
    public Task<DocumentDownload> DownloadApprovedBusinessAsync(Guid id, Guid documentId, Guid? tenantId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadApprovedBusinessDocument.DownloadApprovedBusinessDocumentQuery(id, documentId, tenantId), ct);
    public Task<MembershipApplicationView> RejectAsync(Guid tenantId, Guid id, ApplicationRejectionInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Applications.Commands.RejectApplication.RejectApplicationCommand(tenantId, id, input), ct);
}

internal sealed class MembershipApprovalService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MembershipQuotaGuard quota) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "quota", quota } })
{
    public Task<MembershipApprovalResult> ApproveAsync(Guid tenantId, Guid applicationId, VersionCommand input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Applications.Commands.ApproveApplication.ApproveApplicationCommand(tenantId, applicationId, input), ct);
    public Task<Membership> GetAsync(Guid tenantId, Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetTenantMembership.GetTenantMembershipQuery(tenantId, id), ct);
}

internal sealed class MembershipCatalogService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation, MembershipPromotionService promotions, IPlatformMembershipQuota? platformQuota = null) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "tenantValidation", tenantValidation }, { "promotions", promotions }, { "platformQuota", platformQuota } })
{
    public Task<MembershipPage<MembershipPackage>> PackagesAsync(Guid tenantId, ActiveStatus? status, int page, int size, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.ListPackages.ListPackagesQuery(tenantId, status, page, size), ct);
    public Task<MembershipPackage> GetPackageAsync(Guid tenantId, Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetPackage.GetPackageQuery(tenantId, id), ct);
    public Task<MembershipPackage> WritePackageAsync(Guid tenantId, Guid? id, PackageInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SavePackage.SavePackageCommand(tenantId, id, input), ct);
    public Task<MembershipPackage> SetPackageActiveAsync(Guid tenantId, Guid id, bool active, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SetPackageActive.SetPackageActiveCommand(tenantId, id, active), ct);
    public Task<MembershipOptions> OptionsAsync(Guid companyId, Guid tenantId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetMembershipOptions.GetMembershipOptionsQuery(companyId, tenantId), ct);
}

internal sealed class MembershipDisplayReader(ICompanyDataStore store, TimeProvider? clock = null) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "clock", clock } })
{
    public Task<MembershipPage<MembershipSummary>> MembersAsync(MembershipPage<Membership> page, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayMembers.DisplayMembersQuery(page), ct);
    public Task<MembershipSummary> MemberAsync(Membership member, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayMember.DisplayMemberQuery(member), ct);
    public Task<MembershipPage<MembershipApplicationSummary>> ApplicationsAsync(MembershipPage<MembershipApplication> page, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayApplications.DisplayApplicationsQuery(page), ct);
    public Task<MembershipPage<MembershipInvitationView>> InvitationsAsync(MembershipPage<MembershipInvitationView> page, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayInvitations.DisplayInvitationsQuery(page), ct);
}

internal sealed class MembershipInvitationService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MembershipApplicationService applications, ICompanyOwnerLookup owners, IMembershipInvitationDelivery delivery) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "applications", applications }, { "owners", owners }, { "delivery", delivery } })
{
    public Task<MembershipPage<CompanyLookupItem>> LookupCompaniesAsync(Guid tenantId, string? search, int page, int pageSize, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.LookupCompanies.LookupCompaniesQuery(tenantId, search, page, pageSize), ct);
    public Task<MembershipInvitationView> CreateAsync(Guid tenantId, InvitationCreateInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.CreateInvitation.CreateInvitationCommand(tenantId, input), ct);
    public Task<MembershipPage<MembershipInvitationView>> AssociationListAsync(Guid tenantId, MembershipInvitationStatus? status, int page, int size, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.ListTenantInvitations.ListTenantInvitationsQuery(tenantId, status, page, size), ct);
    public Task<MembershipPage<MembershipInvitationView>> BusinessListAsync(Guid companyId, MembershipInvitationStatus? status, int page, int size, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.ListCompanyInvitations.ListCompanyInvitationsQuery(companyId, status, page, size), ct);
    public Task<MembershipInvitationView> CancelAsync(Guid tenantId, Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.CancelInvitation.CancelInvitationCommand(tenantId, id), ct);
    public Task<MembershipInvitationView> DeclineAsync(Guid companyId, Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.DeclineInvitation.DeclineInvitationCommand(companyId, id), ct);
    public Task<InvitationAcceptanceView> AcceptAsync(Guid companyId, Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.AcceptInvitation.AcceptInvitationCommand(companyId, id), ct);
}

internal sealed class MembershipLeaveService(ICompanyDataStore store, MembershipLifecycleService lifecycle, MembershipPackageService packages) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "lifecycle", lifecycle }, { "packages", packages } })
{
    public Task<Membership> LeaveAsync(Guid company, Guid id, MembershipLeaveInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Commands.LeaveCompanyMembership.LeaveCompanyMembershipCommand(company, id, input), ct);
}

internal sealed class MembershipLifecycleService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MembershipQuotaGuard quota, BillingInvoiceStatusHandler deferred) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "quota", quota }, { "deferred", deferred } })
{
    public Task<MembershipPage<Membership>> ListAsync(Guid tenant, MembershipStatus? status, int page, int size, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListTenantMemberships.ListTenantMembershipsQuery(tenant, status, page, size), ct);
    public Task<Membership> OwnerGetAsync(Guid company, Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetCompanyMembership.GetCompanyMembershipQuery(company, id), ct);
    public Task<MembershipPage<Membership>> OwnerListAsync(Guid company, int page, int size, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListCompanyMemberships.ListCompanyMembershipsQuery(company, page, size), ct);
    public Task<IReadOnlyList<MembershipHistory>> HistoryAsync(Guid tenant, Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetMembershipHistory.GetMembershipHistoryQuery(tenant, id), ct);
    public Task<IReadOnlyList<MembershipHistory>> OwnerHistoryAsync(Guid company, Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.MembershipOwnerHistory.MembershipOwnerHistoryQuery(company, id), ct);
    public Task<Membership> TransitionAsync(Guid tenant, Guid id, MembershipStatus target, MembershipActionInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Commands.TransitionMembership.TransitionMembershipCommand(tenant, id, target, input), ct);
    public Task<Membership> RestoreAsync(Guid tenant, Guid id, VersionCommand input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Commands.MembershipRestore.MembershipRestoreCommand(tenant, id, input), ct);
    public Task<Membership> LeaveAsync(Guid company, Guid id, VersionCommand input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Commands.MembershipLeave.MembershipLeaveCommand(company, id, input), ct);
}

internal sealed class MembershipPackageService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IBillingMembershipFeeClient billing, MembershipQuotaGuard quota, ITargetTenantValidation tenants, MembershipPromotionService promotions, MembershipAllowanceService? allowances = null) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "billing", billing }, { "quota", quota }, { "tenants", tenants }, { "promotions", promotions }, { "allowances", allowances } })
{
    public Task<MembershipRenewalPreview> RenewalPreviewAsync(Guid company, Guid memberId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Queries.PackageRenewalPreview.PackageRenewalPreviewQuery(company, memberId), ct);
    public Task<PackagePurchaseResult> RenewAsync(Guid company, Guid memberId, RenewMembershipPackageInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRenew.PackageRenewCommand(company, memberId, input), ct);
    public Task<PackagePurchaseResult> ChangePlanAsync(Guid company, Guid memberId, ChangeMembershipPackageInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageChangePlan.PackageChangePlanCommand(company, memberId, input), ct);
    public Task<PackageSubscriptionView> ActivateNowAsync(Guid company, Guid memberId, Guid subscriptionId, ApplyMembershipPackageInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageActivateNow.PackageActivateNowCommand(company, memberId, subscriptionId, input), ct);
    public Task<IReadOnlyList<PackageSubscriptionView>> HistoryAsync(Guid company, Guid memberId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Queries.PackageHistory.PackageHistoryQuery(company, memberId), ct);
    public Task<PackagePurchaseResult> PurchaseAsync(Guid company, Guid memberId, PackagePurchaseInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackagePurchase.PackagePurchaseCommand(company, memberId, input), ct);
    public Task<PackagePurchaseResult> RetryAsync(Guid company, Guid memberId, Guid subscriptionId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRetry.PackageRetryCommand(company, memberId, subscriptionId), ct);
    public Task<PackageSubscriptionView> CancelAsync(Guid company, Guid memberId, Guid subscriptionId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageCancel.PackageCancelCommand(company, memberId, subscriptionId), ct);
    public Task<PackageSubscriptionView> AssociationCancelAsync(Guid tenant, Guid memberId, Guid subscriptionId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageAssociationCancel.PackageAssociationCancelCommand(tenant, memberId, subscriptionId), ct);
    public Task<bool> ExpireOverdueAsync(Guid subscriptionId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageExpireOverdue.PackageExpireOverdueCommand(subscriptionId), ct);
    public Task<PackageSubscriptionView> ReconcileAsync(Guid company, Guid memberId, Guid subscriptionId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageReconcile.PackageReconcileCommand(company, memberId, subscriptionId), ct);
}

internal sealed class MembershipPromotionService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock } })
{
    public Task<IReadOnlyList<PromotionView>> ListAsync(Guid tenantId, Guid? packageId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Queries.ListPromotions.ListPromotionsQuery(tenantId, packageId), ct);
    public Task<PromotionView> CreateAsync(Guid tenantId, PromotionInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.PromotionCreate.PromotionCreateCommand(tenantId, input), ct);
    public Task<PromotionView> UpdateAsync(Guid tenantId, Guid id, PromotionInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.PromotionUpdate.PromotionUpdateCommand(tenantId, id, input), ct);
    public Task<PromotionView> EndAsync(Guid tenantId, Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.EndPromotion.EndPromotionCommand(tenantId, id), ct);
    public Task<bool> DeleteAsync(Guid tenantId, Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.DeletePromotion.DeletePromotionCommand(tenantId, id), ct);
    public Task<MembershipPackagePromotion?> ApplicableAsync(Guid tenantId, Guid packageId, PackagePurchaseKind kind, DateTimeOffset now, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Queries.PromotionApplicable.PromotionApplicableQuery(tenantId, packageId, kind, now), ct);
    public Task HydrateAsync(IReadOnlyList<MembershipPackage> packages, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.PromotionHydrate.PromotionHydrateCommand(packages), ct);
}

internal sealed class MembershipQuotaGuard(ICompanyDataStore store, IPlatformMembershipQuota policy) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "policy", policy } })
{
    public Task EnsureAvailableAsync(Guid tenant, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipQuota.Queries.QuotaEnsureAvailable.QuotaEnsureAvailableQuery(tenant), ct);
}

internal sealed class MembershipReminderService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenants) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "tenants", tenants } })
{
    public Task<MembershipReminderView> GetAsync(Guid tenantId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipReminders.Queries.ReminderGet.ReminderGetQuery(tenantId), ct);
    public Task<MembershipReminderView> SaveAsync(Guid tenantId, MembershipReminderInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipReminders.Commands.ReminderSave.ReminderSaveCommand(tenantId, input), ct);
    public static int[] ValidateDays(int[]? days) => MembershipReminderContext.ValidateDays(days);
}

internal sealed class RegistrationService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "storage", storage } })
{
    public Task<RegistrationView> CreateAsync(RegistrationInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Registrations.Commands.CreateRegistration.CreateRegistrationCommand(input), ct);
    public Task<RegistrationView> GetAsync(Guid id, bool admin, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistration.GetRegistrationQuery(id, admin), ct);
    public Task<MyRegistrationPage> MineAsync(BusinessRegistrationStatus? status, int page, int pageSize, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListMyRegistrations.ListMyRegistrationsQuery(status, page, pageSize), ct);
    public Task<RegistrationPage> ListAsync(BusinessRegistrationStatus? status, string? search, int page, int pageSize, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListRegistrations.ListRegistrationsQuery(status, search, page, pageSize), ct);
    public Task<RegistrationView> EditAsync(Guid id, RegistrationInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Registrations.Commands.EditRegistration.EditRegistrationCommand(id, input), ct);
    public Task<RegistrationView> TransitionAsync(Guid id, BusinessRegistrationStatus target, ReviewCommand input, bool admin, bool resubmit, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Registrations.Commands.TransitionRegistration.TransitionRegistrationCommand(id, target, input, admin, resubmit), ct);
    public Task<IReadOnlyList<BusinessRegistrationHistory>> HistoryAsync(Guid id, bool admin, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationHistory.GetRegistrationHistoryQuery(id, admin), ct);
    public Task<IReadOnlyList<RegistrationDocumentView>> DocumentsAsync(Guid id, bool admin, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationDocuments.GetRegistrationDocumentsQuery(id, admin), ct);
    public Task<BusinessRegistrationDocument> AddDocumentAsync(Guid id, DocumentInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Registrations.Commands.RegistrationAddDocument.RegistrationAddDocumentCommand(id, input), ct);
    public Task<BusinessRegistrationDocument> UploadAsync(Guid id, long? version, string documentType, string fileName, string contentType, Stream content, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Documents.Commands.UploadRegistrationDocument.UploadRegistrationDocumentCommand(id, version, documentType, fileName, contentType, content), ct);
    public Task DeleteDocumentAsync(Guid id, Guid documentId, VersionCommand input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Documents.Commands.DeleteRegistrationDocument.DeleteRegistrationDocumentCommand(id, documentId, input), ct);
    public Task<DocumentDownload> DownloadAsync(Guid id, Guid documentId, bool admin, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadRegistrationDocument.DownloadRegistrationDocumentQuery(id, documentId, admin), ct);
}

internal sealed class AiAssistantAccountReader(ICompanyDataStore store, TimeProvider clock, IBillingMembershipFeeClient? billing, IPlatformMembershipQuota? platformQuota = null) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "clock", clock }, { "billing", billing }, { "platformQuota", platformQuota } })
{
    public Task<AiAssistantAccountSnapshot> ReadAsync(Guid tenant, Guid actor, AiAssistantOwnerScope scope, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.AiAssistantAccount.Commands.AccountFactsRead.AccountFactsReadCommand(tenant, actor, scope), ct);
}
