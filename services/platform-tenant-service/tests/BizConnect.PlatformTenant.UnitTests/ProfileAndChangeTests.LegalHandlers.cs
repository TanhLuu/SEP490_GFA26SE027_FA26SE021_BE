using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.Storage;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetOnboardingLegalTenant;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.CheckAssociationLegalAccess;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetAssociationLegal;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.UploadAssociationLegalDocument;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.DeleteAssociationLegalDocument;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.SubmitAssociationLegal;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.ReadAssociationLegalDocument;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.ListAssociationLegalQueue;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetAdminAssociationLegal;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.ReadAdminAssociationLegalDocument;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.ApproveAssociationLegal;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.RejectAssociationLegal;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.RequestAssociationLegalInformation;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.CancelAssociationLegal;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.SuspendOverdueAssociationLegal;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.OpenAssociationReverification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetAssociationLegalBadge;

namespace BizConnect.PlatformTenant.UnitTests;
// Test-only compatibility for the existing cases: every call exercises its production handler.
public sealed partial class ProfileAndChangeTests
{
    private sealed class AssociationVerificationHandlers(object? unused, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog)
    {
        public const int MaximumFileBytes = AssociationVerificationRules.MaximumFileBytes;
        public Task<Guid> OnboardingTenantAsync(Guid registrationId, CancellationToken ct) => new GetOnboardingLegalTenantQueryHandler(null!, null!, null!, account, access, clock, storage, catalog).Handle(new GetOnboardingLegalTenantQuery(registrationId), ct);
        public void Association(Guid tenantId, bool write) => new CheckAssociationLegalAccessCommandHandler(null!, null!, null!, account, access, clock, storage, catalog).Handle(new CheckAssociationLegalAccessCommand(tenantId, write), default).GetAwaiter().GetResult();
        public Task<AssociationLegalView> GetAsync(Guid tenantId, CancellationToken ct) => new GetAssociationLegalQueryHandler(null!, null!, null!, account, access, clock, storage, catalog).Handle(new GetAssociationLegalQuery(tenantId), ct);
        public Task<AssociationLegalView> UploadAsync(Guid tenantId, long? version, string documentType, string fileName, string mediaType, byte[] content, CancellationToken ct) => new UploadAssociationLegalDocumentCommandHandler(null!, null!, null!, account, access, clock, storage, catalog).Handle(new UploadAssociationLegalDocumentCommand(tenantId, version, documentType, fileName, mediaType, content), ct);
        public Task<AssociationLegalView> DeleteDocumentAsync(Guid tenantId, Guid documentId, long version, CancellationToken ct) => new DeleteAssociationLegalDocumentCommandHandler(null!, null!, null!, account, access, clock, storage, catalog).Handle(new DeleteAssociationLegalDocumentCommand(tenantId, documentId, version), ct);
        public Task<AssociationLegalView> SubmitAsync(Guid tenantId, long version, CancellationToken ct) => new SubmitAssociationLegalCommandHandler(null!, null!, null!, account, access, clock, storage, catalog).Handle(new SubmitAssociationLegalCommand(tenantId, version), ct);
        public Task<AssociationVerificationFile> ReadDocumentAsync(Guid tenantId, Guid documentId, CancellationToken ct) => new ReadAssociationLegalDocumentQueryHandler(null!, null!, null!, account, access, clock, storage, catalog).Handle(new ReadAssociationLegalDocumentQuery(tenantId, documentId), ct);
        public Task<IReadOnlyList<AssociationVerificationQueueItem>> QueueAsync(string? status, CancellationToken ct) => new ListAssociationLegalQueueQueryHandler(null!, null!, null!, account, access, clock, storage, catalog).Handle(new ListAssociationLegalQueueQuery(status), ct);
        public Task<AssociationLegalView> AdminGetAsync(Guid tenantId, CancellationToken ct) => new GetAdminAssociationLegalQueryHandler(null!, null!, null!, account, access, clock, storage, catalog).Handle(new GetAdminAssociationLegalQuery(tenantId), ct);
        public Task<AssociationVerificationFile> AdminReadDocumentAsync(Guid tenantId, Guid documentId, CancellationToken ct) => new ReadAdminAssociationLegalDocumentQueryHandler(null!, null!, null!, account, access, clock, storage, catalog).Handle(new ReadAdminAssociationLegalDocumentQuery(tenantId, documentId), ct);
        public Task<AssociationLegalView> ApproveAsync(Guid verificationId, AssociationVerificationDecision input, CancellationToken ct) => new ApproveAssociationLegalCommandHandler(null!, null!, null!, account, access, clock, storage, catalog).Handle(new ApproveAssociationLegalCommand(verificationId, input), ct);
        public Task<AssociationLegalView> RejectAsync(Guid verificationId, AssociationVerificationDecision input, CancellationToken ct) => new RejectAssociationLegalCommandHandler(null!, null!, null!, account, access, clock, storage, catalog).Handle(new RejectAssociationLegalCommand(verificationId, input), ct);
        public Task<AssociationLegalView> RequestMoreInfoAsync(Guid verificationId, AssociationVerificationDecision input, CancellationToken ct) => new RequestAssociationLegalInformationCommandHandler(null!, null!, null!, account, access, clock, storage, catalog).Handle(new RequestAssociationLegalInformationCommand(verificationId, input), ct);
        public Task<AssociationLegalView> CancelAsync(Guid verificationId, AssociationVerificationDecision input, CancellationToken ct) => new CancelAssociationLegalCommandHandler(null!, null!, null!, account, access, clock, storage, catalog).Handle(new CancelAssociationLegalCommand(verificationId, input), ct);
        public Task<AssociationLegalView> SuspendOverdueAsync(Guid verificationId, AssociationVerificationVersion input, CancellationToken ct) => new SuspendOverdueAssociationLegalCommandHandler(null!, null!, null!, account, access, clock, storage, catalog).Handle(new SuspendOverdueAssociationLegalCommand(verificationId, input), ct);
        public Task<AssociationLegalView> OpenReverificationAsync(Guid tenantId, AssociationReverificationRequest input, CancellationToken ct) => new OpenAssociationReverificationCommandHandler(null!, null!, null!, account, access, clock, storage, catalog).Handle(new OpenAssociationReverificationCommand(tenantId, input), ct);
        public Task<AssociationLegalBadge> BadgeAsync(Guid tenantId, CancellationToken ct) => new GetAssociationLegalBadgeQueryHandler(null!, null!, null!, account, access, clock, storage, catalog).Handle(new GetAssociationLegalBadgeQuery(tenantId), ct);
    }
}
