using System.Reflection;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Support;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

// Pure tests of the business owner support channel: no factory, database, container or network.
public sealed class CompanySupportTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 16, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid Company = Guid.NewGuid();
    private static readonly Guid Owner = Guid.NewGuid();

    [Fact]
    public void Company_ticket_has_no_association_and_records_the_owner_confirmation()
    {
        var request = SupportRequest.CreateForCompany(Company, Owner, "ACCOUNT_ACCESS", "Doanh nghiệp bị đình chỉ", "Xin xem xét lại.", Now);
        Assert.Null(request.TenantId); Assert.Equal(Company, request.RequesterCompanyId);
        request.Start(); request.Resolve(Now, "Đã xem xét và khôi phục.");
        request.Close(Now.AddDays(1), Owner);
        Assert.Equal(SupportRequestStatus.CLOSED, request.Status);
        Assert.Equal("BUSINESS_CONFIRMED", request.ClosureReason);
    }

    [Theory]
    [InlineData(true, "BUSINESS_OWNER", false)]   // another company
    [InlineData(false, "ASSOCIATION_ADMIN", false)] // not an owner
    [InlineData(false, "BUSINESS_OWNER", true)]   // platform admins use their own workspace
    public async Task Only_the_confirmed_owner_of_that_company_may_use_the_channel(bool otherCompany, string role, bool superAdmin)
    {
        var (service, calls) = Service(new Account(otherCompany ? Guid.NewGuid() : Company, role, superAdmin));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.CreateAsync(Company, new("ACCOUNT_ACCESS", "Hỏi", "Nội dung"), default));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.ListAsync(Company, 1, 20, default));
        Assert.Empty(calls);
    }

    [Fact]
    public async Task Owner_creates_and_replies_as_the_business_without_any_association_scope()
    {
        var (service, calls) = Service(new Account(Company, "BUSINESS_OWNER", false));
        await service.CreateAsync(Company, new("ACCOUNT_ACCESS", "Doanh nghiệp bị đình chỉ", "Xin xem xét lại."), default);
        await service.ApplyAsync(Company, Guid.NewGuid(), "REPLY", new(Guid.NewGuid(), 1, "Đã bổ sung hồ sơ."), default);
        Assert.Contains(calls, c => c.Method == "CreateForCompanyAsync" && (Guid)c.Args[0]! == Company && (Guid)c.Args[1]! == Owner);
        var reply = Assert.Single(calls, c => c.Method == "ApplyAsync");
        Assert.Null(reply.Args[0]); Assert.Equal("BUSINESS", reply.Args[3]);
        // Platform-only actions are never available to the business.
        await Assert.ThrowsAsync<ApplicationValidationException>(() =>
            service.ApplyAsync(Company, Guid.NewGuid(), "RESOLVE", new(Guid.NewGuid(), 1, "Tự giải quyết"), default));
    }

    [Fact]
    public async Task Recipient_must_be_returned_by_the_server_relation_lookup()
    {
        var (service, calls) = Service(new Account(Company, "BUSINESS_OWNER", false));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.CreateAsync(Company,
            new("MEMBERSHIP_BENEFIT", "Question", "Details", Guid.NewGuid()), default));
        Assert.DoesNotContain(calls, c => c.Method == "CreateForCompanyAsync");
        calls.Clear();
        await service.CreateAsync(Company, new("MEMBERSHIP_BENEFIT", "Question", "Details", Recipient), default);
        Assert.Equal(Recipient, ((CreateSupportRequest)Assert.Single(calls, x => x.Method == "CreateForCompanyAsync").Args[2]!).RecipientTenantId);
    }
    [Fact]
    public async Task Platform_request_does_not_depend_on_company_relation_lookup()
    {
        var (service, calls) = Service(new Account(Company, "BUSINESS_OWNER", false));
        await service.CreateAsync(Company, new("ACCOUNT_ACCESS", "Question", "Details"), default);
        Assert.DoesNotContain(calls, x => x.Method is "TenantIdsAsync" or "RecipientsAsync");
    }
    private static readonly Guid Recipient = Guid.NewGuid();

    private static (CompanySupportService, List<Call>) Service(ICurrentAccount account)
    {
        var calls = new List<Call>();
        T Proxy<T>() where T : class
        {
            var proxy = DispatchProxy.Create<T, Recorder>();
            ((Recorder)(object)proxy).Calls = calls;
            return proxy;
        }
        return (new CompanySupportService(Proxy<ISupportRepository>(), Proxy<ISupportConversationRepository>(),
            Proxy<IPlatformListQueries>(), account, new FixedClock(), Proxy<ICompanySupportRelations>(), Proxy<IAssociationSupportInbox>(),
            new SupportRoutingService(account, new TenantAccessAuthorizer(account), Proxy<ICompanySupportRelations>(), Proxy<IAssociationSupportInbox>(), Proxy<ISupportTargetReader>())), calls);
    }

    public sealed record Call(string Method, object?[] Args);

    public class Recorder : DispatchProxy
    {
        public List<Call> Calls = [];
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Calls.Add(new(method!.Name, args ?? []));
            var response = new SupportRequestResponse(Guid.NewGuid(), null, Owner, "ACCOUNT_ACCESS", "Hỏi", "Nội dung",
                SupportRequestStatus.OPEN, Now, null, [], 1, RequesterCompanyId: Company);
            if (method.ReturnType == typeof(Task<IReadOnlySet<Guid>>)) return Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>{Recipient});
            if (method.ReturnType == typeof(Task<IReadOnlyList<SupportRecipient>>)) return Task.FromResult<IReadOnlyList<SupportRecipient>>([new(Recipient,"Association")]);
            return method.ReturnType == typeof(Task<SupportRequestResponse>) ? Task.FromResult(response)

                : throw new NotSupportedException(method.Name);
        }
    }

    private sealed class Account(Guid company, string role, bool superAdmin) : ICurrentAccount
    {
        public bool IsAuthenticated => true;
        public Guid? AccountId => Owner;
        public Guid? TenantId => null;
        public Guid? CompanyId => company;
        public IReadOnlyCollection<string> Roles => [role];
        public IReadOnlyCollection<string> Permissions => [];
        public bool IsSuperAdmin => superAdmin;
        public bool HasPermission(string permission) => false;
    }

    private sealed class FixedClock : TimeProvider { public override DateTimeOffset GetUtcNow() => Now; }
}
