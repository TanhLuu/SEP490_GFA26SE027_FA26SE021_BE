using System.Linq.Expressions;
using System.Reflection;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;
namespace BizConnect.CompanyMembership.UnitTests;

public sealed class AiAssistantTests
{
    [Fact]
    public async Task OwnerUsesVerifiedActorAndRejectsMalformedInputBeforeDelivery()
    {
        var actor = new Actor(); var client = new Client();
        var store = DispatchProxy.Create<ICompanyStore, Store>(); var data = (Store)(object)store;
        var tenant = Guid.NewGuid(); var company = Guid.NewGuid(); var conversation = Guid.NewGuid();
        data.Company = new Company { CompanyId = company, Status = CompanyStatus.ACTIVE };
        data.Membership = new Membership { CompanyId = company, TenantId = tenant, Status = MembershipStatus.ACTIVE };
        var handler = new AiAssistantHandler(actor, store, client);
        await handler.Handle(new(AiAssistantOperation.Create, tenant, company, null, null), default);
        Assert.Equal(company, actor.Owner); Assert.Equal(actor.AccountId, client.Account); Assert.Equal(1, client.Calls);
        var invalid = await Assert.ThrowsAsync<BusinessException>(() => handler.Handle(new(AiAssistantOperation.Answer, tenant, company, conversation, new("question", Guid.Empty)), default));
        Assert.Equal("AI_INVALID_REQUEST", invalid.Code); Assert.Equal(1, client.Calls);
        actor.Deny = true;
        await Assert.ThrowsAsync<BusinessException>(() => handler.Handle(new(AiAssistantOperation.Create, tenant, company, null, null), default));
        Assert.Equal(1, client.Calls);
    }
    [Fact]
    public async Task OwnerMustHaveActiveCompanyAndActiveMembershipInRequestedTenant()
    {
        var actor = new Actor(); var client = new Client();
        var store = DispatchProxy.Create<ICompanyStore, Store>(); var data = (Store)(object)store;
        var company = Guid.NewGuid(); var tenant = Guid.NewGuid();
        data.Company = new Company { CompanyId = company, Status = CompanyStatus.ACTIVE };
        data.Membership = new Membership { CompanyId = company, TenantId = Guid.NewGuid(), Status = MembershipStatus.ACTIVE };
        var handler = new AiAssistantHandler(actor, store, client);
        await Assert.ThrowsAsync<BusinessException>(() => handler.Handle(new(AiAssistantOperation.Create, tenant, company, null, null), default));
        Assert.Equal(0, client.Calls);
        data.Membership.TenantId = tenant;
        await handler.Handle(new(AiAssistantOperation.Create, tenant, company, null, null), default);
        Assert.Equal(company, actor.Owner); Assert.Equal(1, client.Calls);
        data.Membership.EndsAt = DateTimeOffset.UtcNow.AddDays(-1);
        await Assert.ThrowsAsync<BusinessException>(() => handler.Handle(new(AiAssistantOperation.Create, tenant, company, null, null), default));
        Assert.Equal(1, client.Calls);
        data.Membership.EndsAt = null;
        data.Company.Status = Enum.GetValues<CompanyStatus>().First(s => s != CompanyStatus.ACTIVE);
        await Assert.ThrowsAsync<BusinessException>(() => handler.Handle(new(AiAssistantOperation.Create, tenant, company, null, null), default));
        Assert.Equal(1, client.Calls);
    }
    public class Store : DispatchProxy
    {
        public Company? Company; public Membership? Membership;
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name != "FindAsync") throw new InvalidOperationException("Unexpected store call");
            if (targetMethod.GetGenericArguments()[0] == typeof(Company))
                return Task.FromResult(Company is not null && ((Expression<Func<Company, bool>>)args![0]!).Compile()(Company) ? Company : null);
            return Task.FromResult(Membership is not null && ((Expression<Func<Membership, bool>>)args![0]!).Compile()(Membership) ? Membership : null);
        }
    }
    private sealed class Client : IAiAssistantClient
    {
        public Task<int> MaxQuestionCharsAsync(Guid tenant, CancellationToken ct) => Task.FromResult(8000);
        public int Calls; public Guid Account;
        public Task<object> SendAsync(AiAssistantOperation operation, Guid tenant, Guid actor, Guid? conversation, AiAssistantInput? input, CancellationToken ct, AiAnswerDeltaSink? onDelta = null, AiAssistantOwnerScope? ownerScope = null)
        { Calls++; Account = actor; return Task.FromResult<object>(new object()); }
    }
    private sealed class Actor : IBusinessActor
    {
        public Guid AccountId { get; } = Guid.NewGuid(); public Guid Owner; public bool Deny;
        public Task ApplicantAsync(CancellationToken ct) => throw new InvalidOperationException();
        public Task SuperAdminAsync(CancellationToken ct) => throw new InvalidOperationException();
        public Task OwnerAsync(Guid companyId, CancellationToken ct) { Owner = companyId; if (Deny) throw new BusinessException(403,"DENIED"); return Task.CompletedTask; }
        public Task AssociationAsync(Guid tenantId, CancellationToken ct) => throw new InvalidOperationException("Association chat is not supported");
    }
}
