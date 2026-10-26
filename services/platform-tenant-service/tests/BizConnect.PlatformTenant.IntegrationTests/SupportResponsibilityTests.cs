using System.Net;
using System.Text;
using System.Text.Json;
using BizConnect.PlatformTenant.API.Integration;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Support;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class SupportResponsibilityTests
{
    [Theory]
    [InlineData("MEMBERSHIP_RENEWAL")]
    [InlineData("MEMBERSHIP_APPLICATION")]
    [InlineData("MEMBERSHIP_FEE_PAYMENT")]
    [InlineData("MEMBERSHIP_BENEFIT")]
    [InlineData("EVENT_FEE_PAYMENT")]
    public void Association_business_is_never_sent_to_SA(string code)
    {
        Assert.Throws<DomainValidationException>(() => SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), code, "Question", "Details", DateTimeOffset.UtcNow));
        Assert.Throws<DomainValidationException>(() => SupportRequest.Create(Guid.NewGuid(), Guid.NewGuid(), code, "Question", "Details", DateTimeOffset.UtcNow));
        var ticket = SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), code, "Question", "Details", DateTimeOffset.UtcNow, Guid.NewGuid());
        Assert.Equal(SupportChannel.BUSINESS_TO_AA, SupportRouting.Channel(ticket.RequesterCompanyId, ticket.RecipientTenantId));
    }

    [Theory]
    [InlineData("ACCOUNT_ACCESS")]
    [InlineData("PLATFORM_SUBSCRIPTION_PAYMENT")]
    [InlineData("COMPANY_REGISTRATION")]
    public void Association_receiver_cannot_be_used_for_platform_business(string code) =>
        Assert.Throws<DomainValidationException>(() => SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), code, "Question", "Details", DateTimeOffset.UtcNow, Guid.NewGuid()));

    [Theory]
    [InlineData("Thanh toán")]
    [InlineData("PAYMENT")]
    [InlineData("account_access")]
    [InlineData("0")]
    [InlineData("ACCOUNT_ACCESS ")]
    public void Free_text_unknown_and_numeric_categories_are_rejected(string code) => Assert.Throws<DomainValidationException>(() => SupportRouting.Parse(code));

    [Fact]
    public void Catalog_exposes_only_supported_sender_channels_and_no_unhandled_enum()
    {
        var aa = SupportIssueCatalog.Options(false); var business = SupportIssueCatalog.Options(true);
        Assert.All(aa, item => Assert.Equal(SupportChannel.AA_TO_SA, item.Channel));
        Assert.DoesNotContain(aa, item => item.Code == SupportCategory.MEMBERSHIP_RENEWAL);
        Assert.Single(business, item => item.Code == SupportCategory.MEMBERSHIP_RENEWAL && item.Channel == SupportChannel.BUSINESS_TO_AA);
        Assert.DoesNotContain(business, item => item.Code == SupportCategory.PLATFORM_SUBSCRIPTION_PAYMENT);
        Assert.All(Enum.GetValues<SupportCategory>(), value => Assert.Contains(aa.Concat(business), item => item.Code == value));
    }

    [Fact]
    public async Task Sender_profile_is_derived_from_identity_and_cannot_be_replaced()
    {
        var actor = new Actor(Guid.NewGuid(), Guid.NewGuid(), null, false);
        var service = Routing(actor);
        var input = new CreateSupportRequest("ACCOUNT_ACCESS", "Question", "Details");
        var result = await service.ValidateCompanyAsync(actor.CompanyId!.Value, input, default);
        Assert.Equal(actor.AccountId, result.RelatedObjectId);
        await Assert.ThrowsAsync<ForbiddenException>(() => service.ValidateCompanyAsync(actor.CompanyId.Value, input with { RelatedObjectId = Guid.NewGuid() }, default));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.CompanyTargetsAsync(Guid.NewGuid(), input.Category, null, 1, default));
    }

    [Fact]
    public async Task SA_has_no_membership_link_or_diagnostics_even_for_a_legacy_platform_ticket()
    {
        var actor = new Actor(Guid.NewGuid(), null, null, true);
        var service = Routing(actor);
        var legacy = new SupportRequestResponse(Guid.NewGuid(), null, Guid.NewGuid(), "MEMBERSHIP_RENEWAL", "Question", "Details",
            SupportRequestStatus.OPEN, DateTimeOffset.UtcNow, null, [], RequesterCompanyId: Guid.NewGuid(), RelatedObjectId: Guid.NewGuid());
        Assert.Empty((await service.HandlerContextAsync(legacy, default)).Actions);
        await Assert.ThrowsAsync<ForbiddenException>(() => service.HandlerContextAsync(legacy with { RecipientTenantId = Guid.NewGuid() }, default));
    }

    [Theory]
    [InlineData("MEMBERSHIP_FEE", true, true)]
    [InlineData("PLATFORM_SUBSCRIPTION", true, true)]
    [InlineData("MEMBERSHIP_FEE", false, false)]
    public async Task Invoice_reference_must_match_type_payer_and_recipient(string source, bool otherCompany, bool otherTenant)
    {
        var company = Guid.NewGuid(); var tenant = Guid.NewGuid(); var invoice = Guid.NewGuid();
        var payload = JsonSerializer.Serialize(new { invoice = new { invoiceId = invoice, tenantId = otherTenant ? Guid.NewGuid() : tenant,
            sourceType = source, payerType = "COMPANY", payerId = otherCompany ? Guid.NewGuid() : company, payeeType = "TENANT", payeeId = tenant } });
        var seen = new List<Uri>();
        using var http = new HttpClient(new Handler(request => { seen.Add(request.RequestUri!); Assert.Equal("synthetic", request.Headers.Authorization!.Parameter); return payload; }));
        using var db = new PlatformTenantDbContext(new DbContextOptionsBuilder<PlatformTenantDbContext>().UseNpgsql("Host=127.0.0.1;Database=not_used").Options);
        var context = new DefaultHttpContext(); context.Request.Headers.Authorization = "Bearer synthetic";
        var reader = new SupportTargetReader(http, new HttpContextAccessor { HttpContext = context },
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> { ["PlatformIntegration:BillingBaseUrl"] = "https://billing.test/" }).Build(), db);
        var operation = reader.EnsureAsync(new(SupportCategory.MEMBERSHIP_FEE_PAYMENT, null, company, tenant), invoice, false, default);
        if (otherCompany || otherTenant || source != "MEMBERSHIP_FEE") await Assert.ThrowsAsync<ForbiddenException>(() => operation);
        else await operation;
        Assert.Equal("billing.test", Assert.Single(seen).Host);
    }

    [Fact]
    public async Task Company_registration_opens_the_registration_section_in_the_platform_company_record()
    {
        var company = Guid.NewGuid();
        var request = new SupportRequestResponse(Guid.NewGuid(), null, Guid.NewGuid(), "COMPANY_REGISTRATION", "Question", "Details",
            SupportRequestStatus.OPEN, DateTimeOffset.UtcNow, null, [], RequesterCompanyId: company, RelatedObjectId: company);
        var context = await Routing(new Actor(Guid.NewGuid(), null, null, true)).HandlerContextAsync(request, default);
        var action = Assert.Single(context.Actions);
        Assert.Equal("ADMIN_COMPANY_REGISTRATION", action.Code); Assert.Equal(company, action.ObjectId);
    }

    private static SupportRoutingService Routing(Actor actor) => new(actor, new TenantAccessAuthorizer(actor), new Relations(), new Inbox(), new Targets());
    private sealed record Actor(Guid Id, Guid? CompanyId, Guid? TenantId, bool IsSuperAdmin) : ICurrentAccount
    {
        public bool IsAuthenticated => true; public Guid? AccountId => Id;
        public IReadOnlyCollection<string> Roles => [IsSuperAdmin ? "SUPER_ADMIN" : CompanyId is null ? "ASSOCIATION_ADMIN" : "BUSINESS_OWNER"];
        public IReadOnlyCollection<string> Permissions => [TenantPermissions.SupportRead, TenantPermissions.SupportCreate];
        public bool HasPermission(string code) => Permissions.Contains(code);
    }
    private sealed class Relations : ICompanySupportRelations { public Task<IReadOnlySet<Guid>> TenantIdsAsync(Guid companyId, CancellationToken ct) => throw new Exception("Unexpected relation lookup"); }
    private sealed class Inbox : IAssociationSupportInbox
    {
        public Task<IReadOnlyList<SupportRecipient>> RecipientsAsync(IReadOnlySet<Guid> ids, CancellationToken ct) => throw new Exception("Unexpected inbox lookup");
        public Task<SupportRequestResponse?> GetAsync(Guid tenantId, Guid requestId, CancellationToken ct) => throw new NotSupportedException();
        public Task<PagedResponse<SupportRequestListItemResponse>> ListAsync(Guid tenantId, int page, int size, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class Targets : ISupportTargetReader
    {
        public Task<SupportTargetPage> ListAsync(SupportTargetScope scope, int page, CancellationToken ct) => throw new Exception("Unexpected target lookup");
        public Task EnsureAsync(SupportTargetScope scope, Guid objectId, bool receiver, CancellationToken ct) => throw new Exception("Unexpected target lookup");
    }
    private sealed class Handler(Func<HttpRequestMessage,string> response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(response(request), Encoding.UTF8, "application/json") });
    }
}
