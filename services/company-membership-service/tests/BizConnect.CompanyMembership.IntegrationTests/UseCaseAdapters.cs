using BizConnect.CompanyMembership.Application;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.AiAssistant;
using BizConnect.CompanyMembership.Application.Features.AiAssistantAccount;
using BizConnect.CompanyMembership.Application.Features.AiAssistantAccount.Commands.AccountFactsRead;
using BizConnect.CompanyMembership.Application.Features.AiContext;
using BizConnect.CompanyMembership.Application.Features.AiContext.Commands.SyncAiContext;
using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.ApproveApplication;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.CreateApplication;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.RejectApplication;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.SubmitApplication;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.ApplicationRelationships;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetApplication;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetTenantApplication;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListCompanyApplications;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListTenantApplications;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.AssignCompanyIndustry;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.UnassignCompanyIndustry;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdateCompanyProfile;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdatePublicProfileSettings;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyProfile;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetPublicCompanyProfile;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetVerifiedCompany;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.ListVerifiedCompanies;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Documents.Commands.DeleteRegistrationDocument;
using BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeAssociationTypes;
using BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeDelete;
using BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeSave;
using BizConnect.CompanyMembership.Application.Features.Documents.Commands.UploadRegistrationDocument;
using BizConnect.CompanyMembership.Application.Features.Documents.Queries.DocumentTypeList;
using BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadApprovedBusinessDocument;
using BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadRegistrationDocument;
using BizConnect.CompanyMembership.Application.Features.Industries;
using BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustryDelete;
using BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustrySave;
using BizConnect.CompanyMembership.Application.Features.Industries.Queries.IndustryGet;
using BizConnect.CompanyMembership.Application.Features.Industries.Queries.IndustryList;
using BizConnect.CompanyMembership.Application.Features.Industries.Queries.ListIndustries;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeDelete;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeResetPolicy;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSavePolicy;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSetActive;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeUpload;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDocuments;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDownload;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeLimits;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgePolicy;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberGet;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberPackageHistory;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberViewDocument;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceConsume;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceRegisterExistingConcurrent;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceRelease;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceAssociationQuestionLimit;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceFields;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceUsage;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingIssuedHandle;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusHandleVerifiedBilling;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SavePackage;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SetPackageActive;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetMembershipOptions;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetPackage;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.ListPackages;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.AcceptInvitation;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.CancelInvitation;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.CreateInvitation;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.DeclineInvitation;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.ListCompanyInvitations;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.ListTenantInvitations;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.LookupCompanies;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageActivateNow;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageAssociationCancel;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageChangePlan;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageExpireOverdue;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackagePurchase;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageReconcile;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRenew;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRetry;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Queries.PackageHistory;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Queries.PackageRenewalPreview;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.DeletePromotion;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.EndPromotion;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Queries.ListPromotions;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using BizConnect.CompanyMembership.Application.Features.MembershipReminders;
using BizConnect.CompanyMembership.Application.Features.MembershipReminders.Commands.ReminderSave;
using BizConnect.CompanyMembership.Application.Features.MembershipReminders.Queries.ReminderGet;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.Features.Memberships.Commands.LeaveCompanyMembership;
using BizConnect.CompanyMembership.Application.Features.Memberships.Commands.MembershipRestore;
using BizConnect.CompanyMembership.Application.Features.Memberships.Commands.TransitionMembership;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetCompanyMembership;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetMembershipHistory;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetTenantMembership;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListCompanyMemberships;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListTenantMemberships;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.MembershipOwnerHistory;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Application.Features.Registrations.Commands.CreateRegistration;
using BizConnect.CompanyMembership.Application.Features.Registrations.Commands.EditRegistration;
using BizConnect.CompanyMembership.Application.Features.Registrations.Commands.TransitionRegistration;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistration;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationDocuments;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationHistory;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListMyRegistrations;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListRegistrations;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.CancelChangeRequest;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.CreateChangeRequest;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.DeleteVerificationDocument;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.OpenReverification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.RecallChangeRequest;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.RequestVerificationInfo;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.SubmitVerificationCase;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.UpdateChangeRequest;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.UploadVerificationDocument;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.CountVerificationCases;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.DownloadVerificationDocument;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.GetMyVerificationCase;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.GetVerificationCase;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListChangeDocumentTypes;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListMyVerificationCases;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListProfileChanges;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListVerificationCases;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure;

using MediatR;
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

    /// <summary>Creates a production handler, or a shared *Actions step it injects, from the test dependencies.</summary>
    protected object Build(Type type)
    {
        var ctor = type.GetConstructors().Single();
        var args = ctor.GetParameters().Select(p => Find(p.Name!, p.ParameterType)
            ?? (p.ParameterType.Name.EndsWith("Actions", StringComparison.Ordinal) && p.ParameterType.Assembly == type.Assembly ? Build(p.ParameterType)
            : p.Name == "mediator" ? this : p.HasDefaultValue ? p.DefaultValue : typeof(MediatR.ISender).IsAssignableFrom(p.ParameterType) ? this
            : throw new InvalidOperationException("Missing test dependency " + p.Name + ":" + p.ParameterType.Name))).ToArray();
        return ctor.Invoke(args);
    }

    private object Handle(object request, CancellationToken ct)
    {
        var handlerType = typeof(BizConnect.CompanyMembership.Application.DependencyInjection).Assembly.GetTypes().Single(t => !t.IsAbstract && t.GetInterfaces().Any(i => i.IsGenericType && (i.GetGenericTypeDefinition() == typeof(MediatR.IRequestHandler<, >) || i.GetGenericTypeDefinition() == typeof(MediatR.IRequestHandler<>)) && i.GetGenericArguments()[0] == request.GetType()));
        var handler = Build(handlerType);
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
    public Task<AiPolicyView> ResolvePolicyAsync(Guid? tenant, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.Knowledge.AssociationKnowledgeActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.Knowledge.AssociationKnowledgeActions))).KnowledgeResolvePolicyAsync(tenant, ct);
    public Task<AiPolicyView> PolicyAsync(Guid tenant, Guid? company, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgePolicy.KnowledgePolicyQuery(tenant, company), ct);
    public Task<AiPolicyView> SavePolicyAsync(Guid tenant, AiPolicyInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSavePolicy.KnowledgeSavePolicyCommand(tenant, input), ct);
    public Task<bool> ResetPolicyAsync(Guid tenant, long version, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeResetPolicy.KnowledgeResetPolicyCommand(tenant, version), ct);
    public Task<object> LimitsAsync(Guid tenant, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeLimits.KnowledgeLimitsQuery(tenant), ct);
    public Task<IReadOnlyList<KnowledgeDocumentView>> DocumentsAsync(Guid tenant, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDocuments.KnowledgeDocumentsQuery(tenant), ct);
    public Task<KnowledgeFileDownload> DownloadAsync(Guid tenant, Guid document, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDownload.KnowledgeDownloadQuery(tenant, document), ct);
    public void ValidateUpload(string title, string filename, long bytes) => ((BizConnect.CompanyMembership.Application.Features.Knowledge.AssociationKnowledgeActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.Knowledge.AssociationKnowledgeActions))).KnowledgeValidateUploadAsync(title, filename, bytes, default).GetAwaiter().GetResult();
    public Task<KnowledgeDocumentView> UploadAsync(Guid tenant, Guid? document, long? version, string title, string filename, string contentType, long bytes, Stream stream, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeUpload.KnowledgeUploadCommand(tenant, document, version, title, filename, contentType, bytes, stream), ct);
    public Task<KnowledgeDocumentView> SetActiveAsync(Guid tenant, Guid document, long version, bool active, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSetActive.KnowledgeSetActiveCommand(tenant, document, version, active), ct);
    public Task DeleteAsync(Guid tenant, Guid document, long version, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeDelete.KnowledgeDeleteCommand(tenant, document, version), ct);
    public static Task<AiPolicyView> ResolvePolicyAsync(ICompanyDataStore store, Guid? tenant, CancellationToken ct) => AssociationKnowledgeActions.ResolvePolicyAsync(store, tenant, ct);
    public static string DeletePending => AssociationKnowledgeActions.DeletePending;
    public static string DeleteIncomplete => AssociationKnowledgeActions.DeleteIncomplete;
}

internal sealed class BillingInvoiceIssuedHandler(ICompanyDataStore store, IBillingMembershipFeeClient billing, TimeProvider clock) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "billing", billing }, { "clock", clock } })
{
    public Task<BillingEventResult> HandleAsync(BillingInvoiceEvent message, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingIssuedHandle.BillingIssuedHandleCommand(message), ct);
    public static string EventType => BillingInvoiceIssuedHandlerActions.EventType;
}

internal sealed class BillingInvoiceStatusHandler(ICompanyDataStore store, TimeProvider clock, IBillingMembershipFeeClient billing) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "clock", clock }, { "billing", billing } })
{
    public Task<BillingEventResult> HandleVerifiedBillingAsync(BillingInvoiceEvent message, CancellationToken ct, int? expectedRetryCount = null) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusHandleVerifiedBilling.BillingStatusHandleVerifiedBillingCommand(message, expectedRetryCount), ct);
    public Task ReconcilePurchaseAsync(Guid subscriptionId, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.MembershipBilling.BillingInvoiceStatusHandlerActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.MembershipBilling.BillingInvoiceStatusHandlerActions))).BillingStatusReconcilePurchaseAsync(subscriptionId, ct);
    public Task<int> ActivateDeferredAsync(Guid companyId, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.MembershipBilling.BillingInvoiceStatusHandlerActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.MembershipBilling.BillingInvoiceStatusHandlerActions))).BillingStatusActivateDeferredAsync(companyId, ct);
    public Task<IReadOnlyList<MembershipPackageSubscription>> PaidPendingAsync(Membership member, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.MembershipBilling.BillingInvoiceStatusHandlerActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.MembershipBilling.BillingInvoiceStatusHandlerActions))).PaidPendingAsync(member, ct);
    public Task<int> ActivateDeferredAsync(Membership member, IReadOnlyList<MembershipPackageSubscription> paid, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.MembershipBilling.BillingInvoiceStatusHandlerActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.MembershipBilling.BillingInvoiceStatusHandlerActions))).BillingStatusActivateDeferredForMembershipAsync(member, paid, ct);
    public Task<bool> AdvanceScheduledAsync(Guid membershipId, Guid tenantId, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.MembershipBilling.BillingInvoiceStatusHandlerActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.MembershipBilling.BillingInvoiceStatusHandlerActions))).BillingStatusAdvanceScheduledAsync(membershipId, tenantId, ct);
}

internal sealed class CompanyProfileService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyRepresentativeLookup? representatives = null) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "representatives", representatives } })
{
    public Task<OwnerProfile> GetAsync(Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyProfile.GetCompanyProfileQuery(id), ct);
    public Task<AdminCompanyPage> AdminListAsync(CompanyStatus? status, string? search, int page, int pageSize, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Companies.Queries.ListVerifiedCompanies.ListVerifiedCompaniesQuery(status, search, page, pageSize), ct);
    public Task<AdminCompanyDetail> AdminGetAsync(Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetVerifiedCompany.GetVerifiedCompanyQuery(id), ct);
    public Task<PublicProfile> PublicAsync(Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetPublicCompanyProfile.GetPublicCompanyProfileQuery(id), ct);
    public Task<CompanyView> UpdatePublicSettingsAsync(Guid id, PublicProfileSettingsInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdatePublicProfileSettings.UpdatePublicProfileSettingsCommand(id, input), ct);
    public Task<CompanyView> UpdateAsync(Guid id, ProfileInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdateCompanyProfile.UpdateCompanyProfileCommand(id, input), ct);
    public Task<CompanyIndustryView> IndustryAsync(Guid companyId, Guid industryId, VersionCommand input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Companies.Commands.AssignCompanyIndustry.AssignCompanyIndustryCommand(companyId, industryId, input), ct);
    public Task<bool> UnassignIndustryAsync(Guid companyId, Guid industryId, VersionCommand input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Companies.Commands.UnassignCompanyIndustry.UnassignCompanyIndustryCommand(companyId, industryId, input), ct);
    public Task<IReadOnlyList<IndustryCatalogView>> IndustriesAsync(string? search, int page, int pageSize, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Industries.Queries.ListIndustries.ListIndustriesQuery(search, page, pageSize), ct);
}

internal sealed class CompanySuspensionService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, BillingInvoiceStatusHandler billing) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "billing", billing } })
{
    public Task<Company> SuspendAsync(Guid companyId, CompanyStatusInput input, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.Companies.CompanySuspensionActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.Companies.CompanySuspensionActions))).CompanySuspendAsync(companyId, input, ct);
    public Task<Company> RestoreAsync(Guid companyId, CompanyStatusInput input, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.Companies.CompanySuspensionActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.Companies.CompanySuspensionActions))).CompanyRestoreAsync(companyId, input, ct);
    public void SuspendLoaded(Company company, string reason) => ((BizConnect.CompanyMembership.Application.Features.Companies.CompanySuspensionActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.Companies.CompanySuspensionActions))).CompanySuspendLoadedAsync(company, reason, default).GetAwaiter().GetResult();
    public Task RestoreLoadedAsync(Company company, string reason, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.Companies.CompanySuspensionActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.Companies.CompanySuspensionActions))).CompanyRestoreLoadedAsync(company, reason, ct);
}

internal sealed class CompanyVerificationService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, CompanySuspensionService suspensions) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "storage", storage }, { "suspensions", suspensions } })
{
    public Task<VerificationCaseView> CreateChangeRequestAsync(Guid companyId, ChangeRequestInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Commands.CreateChangeRequest.CreateChangeRequestCommand(companyId, input), ct);
    public Task<VerificationCaseView> UpdateChangeRequestAsync(Guid companyId, Guid caseId, ChangeRequestUpdateInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Commands.UpdateChangeRequest.UpdateChangeRequestCommand(companyId, caseId, input), ct);
    public Task<CompanyVerificationDocumentView> UploadAsync(Guid companyId, Guid caseId, long? version, string documentType, string fileName, string contentType, Stream content, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Commands.UploadVerificationDocument.UploadVerificationDocumentCommand(companyId, caseId, version, documentType, fileName, contentType, content), ct);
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
    public Task<VerificationCaseView> StartReviewAsync(Guid caseId, VersionCommand input, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.Verification.CompanyVerificationActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.Verification.CompanyVerificationActions))).VerificationStartReviewAsync(caseId, input, ct);
    public Task<VerificationCaseView> RequestMoreInfoAsync(Guid caseId, VerificationMoreInfoInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Verification.Commands.RequestVerificationInfo.RequestVerificationInfoCommand(caseId, input), ct);
    public Task<VerificationCaseView> ApproveAsync(Guid caseId, VerificationDecisionInput input, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.Verification.CompanyVerificationActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.Verification.CompanyVerificationActions))).VerificationApproveAsync(caseId, input, ct);
    public Task<VerificationCaseView> RejectAsync(Guid caseId, VerificationDecisionInput input, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.Verification.CompanyVerificationActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.Verification.CompanyVerificationActions))).VerificationRejectAsync(caseId, input, ct);
    public Task<VerificationCaseView> WithdrawAsync(Guid caseId, VerificationDecisionInput input, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.Verification.CompanyVerificationActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.Verification.CompanyVerificationActions))).VerificationWithdrawAsync(caseId, input, ct);
}

internal sealed class DocumentTypeCatalogService(ICompanyDataStore store, IBusinessActor actor, BizConnect.Caching.IReadCache? cache = null) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "cache", cache } })
{
    public Task<MembershipPage<RegistrationDocumentTypeView>> ListAsync(string? search, ActiveStatus? status, int page, int size, CancellationToken ct, string? audience = null) => Send(new BizConnect.CompanyMembership.Application.Features.Documents.Queries.DocumentTypeList.DocumentTypeListQuery(search, status, page, size, audience), ct);
    public Task<IReadOnlyList<AssociationDocumentType>> AssociationTypesAsync(CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeAssociationTypes.DocumentTypeAssociationTypesCommand(), ct);
    public Task<RegistrationDocumentTypeView> SaveAsync(Guid? id, DocumentTypeInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeSave.DocumentTypeSaveCommand(id, input), ct);
    public Task DeleteAsync(Guid id, VersionCommand input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeDelete.DocumentTypeDeleteCommand(id, input), ct);
    public static Guid LockId => DocumentTypeCatalogActions.LockId;

    public static Task<RegistrationDocumentType> RequireActiveAsync(ICompanyDataStore store, string code, CancellationToken ct) => DocumentTypeCatalogActions.RequireActiveAsync(store, code, ct);
}

internal sealed class IndustryCatalogService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, BizConnect.Caching.IReadCache? cache = null) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "cache", cache } })
{
    public Task<MembershipPage<IndustryCatalogView>> ListAsync(string? search, ActiveStatus? status, int page, int pageSize, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Industries.Queries.IndustryList.IndustryListQuery(search, status, page, pageSize), ct);
    public Task<IndustryCatalogView> GetAsync(Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Industries.Queries.IndustryGet.IndustryGetQuery(id), ct);
    public Task<IndustryCatalogView> SaveAsync(Guid? id, IndustryCatalogInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustrySave.IndustrySaveCommand(id, input), ct);
    public Task DeleteAsync(Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustryDelete.IndustryDeleteCommand(id), ct);
    public static Guid LockId => IndustryCatalogActions.LockId;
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
    public Task<long> QuestionLimitAsync(Guid tenant, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.MembershipAllowances.MembershipAllowanceActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.MembershipAllowances.MembershipAllowanceActions))).AllowanceQuestionLimitAsync(tenant, ct);
    public Task<long> AssociationQuestionLimitAsync(Guid tenant, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceAssociationQuestionLimit.AllowanceAssociationQuestionLimitQuery(tenant), ct);
    public Task<AllowanceDecision> ConsumeAsync(AllowanceConsumeInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceConsume.AllowanceConsumeCommand(input), ct);
    public Task<int> RegisterExistingConcurrentAsync(AllowanceBaselineInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceRegisterExistingConcurrent.AllowanceRegisterExistingConcurrentCommand(input), ct);
    public Task<AllowanceDecision> ReleaseAsync(AllowanceConsumeInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceRelease.AllowanceReleaseCommand(input), ct);
    public Task<MembershipAllowancesView> UsageAsync(Guid tenant, Guid company, bool association, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceUsage.AllowanceUsageQuery(tenant, company, association), ct);
    public Task<MembershipAllowancesView> ReadUsageAsync(Guid tenant, Guid company, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.MembershipAllowances.MembershipAllowanceActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.MembershipAllowances.MembershipAllowanceActions))).AllowanceReadUsageAsync(tenant, company, ct);
}

internal sealed class MembershipApplicationService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation, IDocumentStorage storage) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "tenantValidation", tenantValidation }, { "storage", storage } })
{
    public Task<MembershipApplicationView> CreateAsync(Guid companyId, ApplicationCreateInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Applications.Commands.CreateApplication.CreateApplicationCommand(companyId, input), ct);
    public Task<MembershipApplicationView> CreateDraftInTransactionAsync(Company company, Guid tenantId, Guid? invitationId, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.Applications.MembershipApplicationActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.Applications.MembershipApplicationActions))).ApplicationCreateDraftInTransactionAsync(company, tenantId, invitationId, ct);
    public Task<MembershipApplicationView> CreateSubmittedInTransactionAsync(Company company, Guid tenantId, Guid invitationId, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.Applications.MembershipApplicationActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.Applications.MembershipApplicationActions))).ApplicationCreateSubmittedInTransactionAsync(company, tenantId, invitationId, ct);
    public Task<IReadOnlyList<AssociationRelationship>> RelationshipsAsync(Guid companyId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Applications.Queries.ApplicationRelationships.ApplicationRelationshipsQuery(companyId), ct);
    public Task<MembershipApplicationView> GetAsync(Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetApplication.GetApplicationQuery(id), ct);
    public Task<MembershipApplicationView> ReviewAsync(Guid tenantId, Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetTenantApplication.GetTenantApplicationQuery(tenantId, id), ct);
    public Task<MembershipPage<MembershipApplicationSummary>> ListOwnedAsync(Guid companyId, MembershipApplicationStatus? status, int page, int size, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListCompanyApplications.ListCompanyApplicationsQuery(companyId, status, page, size), ct);
    public async Task<MembershipPage<MembershipApplication>> ListAsync(Guid tenantId, MembershipApplicationStatus? status, string? search, int page, int size, CancellationToken ct) { var p = await Send(new BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListTenantApplications.ListTenantApplicationsQuery(tenantId, status, search, page, size), ct); return new(p.Items.Select(x => x.Record).ToArray(), p.Page, p.PageSize, p.Total); }
    public Task<MembershipApplicationView> SubmitAsync(Guid id, VersionCommand input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Applications.Commands.SubmitApplication.SubmitApplicationCommand(id, input), ct);
    public Task<DocumentDownload> DownloadApprovedBusinessAsync(Guid id, Guid documentId, Guid? tenantId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadApprovedBusinessDocument.DownloadApprovedBusinessDocumentQuery(id, documentId, tenantId), ct);
    public Task<MembershipApplicationView> RejectAsync(Guid tenantId, Guid id, ApplicationRejectionInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Applications.Commands.RejectApplication.RejectApplicationCommand(tenantId, id, input), ct);
}

internal sealed class MembershipApprovalService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MembershipQuotaGuard quota) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "quota", quota } })
{
    public Task<MembershipApprovalResult> ApproveAsync(Guid tenantId, Guid applicationId, VersionCommand input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Applications.Commands.ApproveApplication.ApproveApplicationCommand(tenantId, applicationId, input), ct);
    public async Task<Membership> GetAsync(Guid tenantId, Guid id, CancellationToken ct) => (await Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetTenantMembership.GetTenantMembershipQuery(tenantId, id), ct)).Record;
}

internal sealed class MembershipCatalogService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation, MembershipPromotionService promotions, IPlatformMembershipQuota? platformQuota = null) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "tenantValidation", tenantValidation }, { "promotions", promotions }, { "platformQuota", platformQuota } })
{
    public Task<MembershipPage<MembershipPackageView>> PackagesAsync(Guid tenantId, ActiveStatus? status, int page, int size, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.ListPackages.ListPackagesQuery(tenantId, status, page, size), ct);
    public Task<MembershipPackageView> GetPackageAsync(Guid tenantId, Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetPackage.GetPackageQuery(tenantId, id), ct);
    public Task<MembershipPackageView> WritePackageAsync(Guid tenantId, Guid? id, PackageInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SavePackage.SavePackageCommand(tenantId, id, input), ct);
    public Task<MembershipPackageView> SetPackageActiveAsync(Guid tenantId, Guid id, bool active, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SetPackageActive.SetPackageActiveCommand(tenantId, id, active), ct);
    public Task<MembershipOptions> OptionsAsync(Guid companyId, Guid tenantId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetMembershipOptions.GetMembershipOptionsQuery(companyId, tenantId), ct);
}

internal sealed class MembershipDisplayReader(ICompanyDataStore store, TimeProvider? clock = null) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "clock", clock } })
{
    public Task<MembershipPage<MembershipSummary>> MembersAsync(MembershipPage<Membership> page, CancellationToken ct) => Display().MembersAsync(page, ct);
    public Task<MembershipSummary> MemberAsync(Membership member, CancellationToken ct) => Display().MemberAsync(member, ct);
    public Task<MembershipPage<MembershipApplicationSummary>> ApplicationsAsync(MembershipPage<MembershipApplication> page, CancellationToken ct) => Display().ApplicationsAsync(page, ct);
    public Task<MembershipPage<MembershipInvitationView>> InvitationsAsync(MembershipPage<MembershipInvitationView> page, CancellationToken ct) => Display().InvitationsAsync(page, ct);
    private BizConnect.CompanyMembership.Application.Features.Memberships.MembershipDisplayReaderActions Display() => (BizConnect.CompanyMembership.Application.Features.Memberships.MembershipDisplayReaderActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.Memberships.MembershipDisplayReaderActions));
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
    public Task<MembershipView> LeaveAsync(Guid company, Guid id, MembershipLeaveInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Commands.LeaveCompanyMembership.LeaveCompanyMembershipCommand(company, id, input), ct);
}

internal sealed class MembershipLifecycleService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MembershipQuotaGuard quota, BillingInvoiceStatusHandler deferred) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "quota", quota }, { "deferred", deferred } })
{
    public async Task<MembershipPage<Membership>> ListAsync(Guid tenant, MembershipStatus? status, int page, int size, CancellationToken ct) { var p = await Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListTenantMemberships.ListTenantMembershipsQuery(tenant, status, page, size), ct); return new(p.Items.Select(x => x.Record).ToArray(), p.Page, p.PageSize, p.Total); }
    public async Task<Membership> OwnerGetAsync(Guid company, Guid id, CancellationToken ct) => (await Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetCompanyMembership.GetCompanyMembershipQuery(company, id), ct)).Record;
    public async Task<MembershipPage<Membership>> OwnerListAsync(Guid company, int page, int size, CancellationToken ct) { var p = await Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListCompanyMemberships.ListCompanyMembershipsQuery(company, page, size), ct); return new(p.Items.Select(x => x.Record).ToArray(), p.Page, p.PageSize, p.Total); }
    public Task<IReadOnlyList<MembershipHistoryView>> HistoryAsync(Guid tenant, Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetMembershipHistory.GetMembershipHistoryQuery(tenant, id), ct);
    public Task<IReadOnlyList<MembershipHistoryView>> OwnerHistoryAsync(Guid company, Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.MembershipOwnerHistory.MembershipOwnerHistoryQuery(company, id), ct);
    public Task<MembershipView> TransitionAsync(Guid tenant, Guid id, MembershipStatus target, MembershipActionInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Commands.TransitionMembership.TransitionMembershipCommand(tenant, id, target, input), ct);
    public Task<MembershipView> RestoreAsync(Guid tenant, Guid id, VersionCommand input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Commands.MembershipRestore.MembershipRestoreCommand(tenant, id, input), ct);
    public Task<Membership> LeaveAsync(Guid company, Guid id, VersionCommand input, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.Memberships.MembershipLifecycleActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.Memberships.MembershipLifecycleActions))).MembershipLeaveAsync(company, id, input, ct);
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
    public Task<PackageSubscriptionView> CancelAsync(Guid company, Guid memberId, Guid subscriptionId, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.MembershipPackages.MembershipPackageActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.MembershipPackages.MembershipPackageActions))).PackageCancelAsync(company, memberId, subscriptionId, ct);
    public Task<PackageSubscriptionView> AssociationCancelAsync(Guid tenant, Guid memberId, Guid subscriptionId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageAssociationCancel.PackageAssociationCancelCommand(tenant, memberId, subscriptionId), ct);
    public Task<bool> ExpireOverdueAsync(Guid subscriptionId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageExpireOverdue.PackageExpireOverdueCommand(subscriptionId), ct);
    public Task<PackageSubscriptionView> ReconcileAsync(Guid company, Guid memberId, Guid subscriptionId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageReconcile.PackageReconcileCommand(company, memberId, subscriptionId), ct);
}

internal sealed class MembershipPromotionService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock } })
{
    public Task<IReadOnlyList<PromotionView>> ListAsync(Guid tenantId, Guid? packageId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Queries.ListPromotions.ListPromotionsQuery(tenantId, packageId), ct);
    public Task<PromotionView> CreateAsync(Guid tenantId, PromotionInput input, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.MembershipPromotions.MembershipPromotionActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.MembershipPromotions.MembershipPromotionActions))).PromotionCreateAsync(tenantId, input, ct);
    public Task<PromotionView> UpdateAsync(Guid tenantId, Guid id, PromotionInput input, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.MembershipPromotions.MembershipPromotionActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.MembershipPromotions.MembershipPromotionActions))).PromotionUpdateAsync(tenantId, id, input, ct);
    public Task<PromotionView> EndAsync(Guid tenantId, Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.EndPromotion.EndPromotionCommand(tenantId, id), ct);
    public Task<bool> DeleteAsync(Guid tenantId, Guid id, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.DeletePromotion.DeletePromotionCommand(tenantId, id), ct);
    public Task<MembershipPackagePromotion?> ApplicableAsync(Guid tenantId, Guid packageId, PackagePurchaseKind kind, DateTimeOffset now, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.MembershipPromotions.MembershipPromotionActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.MembershipPromotions.MembershipPromotionActions))).PromotionApplicableAsync(tenantId, packageId, kind, now, ct);
    public Task HydrateAsync(IReadOnlyList<MembershipPackage> packages, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.MembershipPromotions.MembershipPromotionActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.MembershipPromotions.MembershipPromotionActions))).PromotionHydrateAsync(packages, ct);
}

internal sealed class MembershipQuotaGuard(ICompanyDataStore store, IPlatformMembershipQuota policy) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "policy", policy } })
{
    public Task EnsureAvailableAsync(Guid tenant, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.MembershipQuota.MembershipQuotaGuardActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.MembershipQuota.MembershipQuotaGuardActions))).QuotaEnsureAvailableAsync(tenant, ct);
}

internal sealed class MembershipReminderService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenants) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "tenants", tenants } })
{
    public Task<MembershipReminderView> GetAsync(Guid tenantId, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipReminders.Queries.ReminderGet.ReminderGetQuery(tenantId), ct);
    public Task<MembershipReminderView> SaveAsync(Guid tenantId, MembershipReminderInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.MembershipReminders.Commands.ReminderSave.ReminderSaveCommand(tenantId, input), ct);
    public static int[] ValidateDays(int[]? days) => MembershipReminderActions.ValidateDays(days);
}

internal sealed class RegistrationService(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "actor", actor }, { "clock", clock }, { "storage", storage } })
{
    public Task<RegistrationView> CreateAsync(RegistrationInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Registrations.Commands.CreateRegistration.CreateRegistrationCommand(input), ct);
    public Task<RegistrationView> GetAsync(Guid id, bool admin, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistration.GetRegistrationQuery(id, admin), ct);
    public Task<MyRegistrationPage> MineAsync(BusinessRegistrationStatus? status, int page, int pageSize, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListMyRegistrations.ListMyRegistrationsQuery(status, page, pageSize), ct);
    public Task<RegistrationPage> ListAsync(BusinessRegistrationStatus? status, string? search, int page, int pageSize, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListRegistrations.ListRegistrationsQuery(status, search, page, pageSize), ct);
    public Task<RegistrationView> EditAsync(Guid id, RegistrationInput input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Registrations.Commands.EditRegistration.EditRegistrationCommand(id, input), ct);
    public Task<RegistrationView> TransitionAsync(Guid id, BusinessRegistrationStatus target, ReviewCommand input, bool admin, bool resubmit, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Registrations.Commands.TransitionRegistration.TransitionRegistrationCommand(id, target, input, admin, resubmit), ct);
    public Task<IReadOnlyList<BusinessRegistrationHistoryView>> HistoryAsync(Guid id, bool admin, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationHistory.GetRegistrationHistoryQuery(id, admin), ct);
    public Task<IReadOnlyList<RegistrationDocumentView>> DocumentsAsync(Guid id, bool admin, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationDocuments.GetRegistrationDocumentsQuery(id, admin), ct);
    public Task<BusinessRegistrationDocument> AddDocumentAsync(Guid id, DocumentInput input, CancellationToken ct) => ((BizConnect.CompanyMembership.Application.Features.Registrations.RegistrationActions)Build(typeof(BizConnect.CompanyMembership.Application.Features.Registrations.RegistrationActions))).RegistrationAddDocumentAsync(id, input, ct);
    public Task<BusinessRegistrationDocumentView> UploadAsync(Guid id, long? version, string documentType, string fileName, string contentType, Stream content, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Documents.Commands.UploadRegistrationDocument.UploadRegistrationDocumentCommand(id, version, documentType, fileName, contentType, content), ct);
    public Task DeleteDocumentAsync(Guid id, Guid documentId, VersionCommand input, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Documents.Commands.DeleteRegistrationDocument.DeleteRegistrationDocumentCommand(id, documentId, input), ct);
    public Task<DocumentDownload> DownloadAsync(Guid id, Guid documentId, bool admin, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadRegistrationDocument.DownloadRegistrationDocumentQuery(id, documentId, admin), ct);
}

internal sealed class AiAssistantAccountReader(ICompanyDataStore store, TimeProvider clock, IBillingMembershipFeeClient? billing, IPlatformMembershipQuota? platformQuota = null) : TestUseCases(new Dictionary<string, object?> { { "store", store }, { "clock", clock }, { "billing", billing }, { "platformQuota", platformQuota } })
{
    public Task<AiAssistantAccountSnapshot> ReadAsync(Guid tenant, Guid actor, AiAssistantOwnerScope scope, CancellationToken ct) => Send(new BizConnect.CompanyMembership.Application.Features.AiAssistantAccount.Commands.AccountFactsRead.AccountFactsReadCommand(tenant, actor, scope), ct);
}
