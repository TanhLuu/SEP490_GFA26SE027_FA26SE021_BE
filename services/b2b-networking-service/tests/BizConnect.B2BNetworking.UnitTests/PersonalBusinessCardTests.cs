using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessCards;
using BizConnect.B2BNetworking.Application.Meetings;
using Xunit;
namespace BizConnect.B2BNetworking.UnitTests;

public sealed class PersonalBusinessCardTests
{
    [Fact]
    public async Task Every_owner_of_the_same_company_gets_the_same_fixed_QR_and_current_rich_profile()
    {
        var company = Guid.NewGuid(); var profiles = new Profiles(company); var name = new Profile();
        var first = await Handler(company, Guid.NewGuid(), profiles, name).Handle(new(company), default);
        name.Name = "Updated representative"; profiles.Email = "new@example.test";
        var second = await Handler(company, Guid.NewGuid(), profiles, name).Handle(new(company), default);
        Assert.Equal(first.QrData, second.QrData);
        Assert.Equal(company, CompanyCardQr.Read(first.QrData));
        Assert.Equal("Updated representative", second.Details.RepresentativeName);
        Assert.Equal("new@example.test", second.Details.Email);
        Assert.NotEmpty(second.Details.Industries); Assert.NotNull(second.Details.Phone);
        Assert.NotEqual(first.QrData, CompanyCardQr.For(Guid.NewGuid()));
    }
    [Fact]
    public async Task Scan_uses_only_the_public_profile_and_checks_company_and_package()
    {
        var company=Guid.NewGuid(); var profiles=new Profiles(company); var authority=new Authority();var package=new Package();
        var resolver=new BusinessCardResolver(profiles,authority,package);
        var scan=await resolver.ResolveAsync(CompanyCardQr.For(company),default);
        Assert.False(profiles.LastOwn); Assert.Null(scan.Email); Assert.Null(scan.TaxId);
        package.Allowed=false;
        Assert.Equal(403,(await Assert.ThrowsAsync<RequestFailure>(()=>resolver.ResolveAsync(CompanyCardQr.For(company),default))).Status);
        authority.Active=false;
        Assert.Equal(404,(await Assert.ThrowsAsync<RequestFailure>(()=>resolver.ResolveAsync(CompanyCardQr.For(company),default))).Status);
    }
    [Fact]
    public async Task Own_profile_requires_verified_owner_and_active_company_without_using_membership_entitlement()
    {
        var company=Guid.NewGuid();var profiles=new Profiles(company);var actor=new Actor(Guid.NewGuid(),Guid.NewGuid());
        await Assert.ThrowsAsync<RequestFailure>(()=>new GetPersonalBusinessCardHandler(profiles,new Profile(),new Verifier(),actor,new Authority()).Handle(new(company),default));
        actor=new(company,Guid.NewGuid());
        await Assert.ThrowsAsync<RequestFailure>(()=>new GetPersonalBusinessCardHandler(profiles,new Profile(),new Verifier(false),actor,new Authority()).Handle(new(company),default));
        await Assert.ThrowsAsync<RequestFailure>(()=>new GetPersonalBusinessCardHandler(profiles,new Profile(),new Verifier(),actor,new Authority{Active=false}).Handle(new(company),default));
    }
    [Fact]
    public void QR_is_a_strict_public_company_identifier_and_old_codes_are_rejected()
    {
        foreach(var bad in new[]{"", "bc1.old-issued-token", "manual-code", "bizconnect:company:v1:"+Guid.Empty, "bizconnect:company:v1:"+Guid.NewGuid().ToString("N"),new string('x',2049)})
            Assert.Null(CompanyCardQr.Read(bad));
    }
    private static GetPersonalBusinessCardHandler Handler(Guid company,Guid account,Profiles profiles,Profile name)=>new(profiles,name,new Verifier(),new Actor(company,account),new Authority());
    private sealed class Profile:IBusinessCardOwnerProfile { public string Name="Representative";public Task<string>NameAsync(Guid account,CancellationToken ct)=>Task.FromResult(Name); }
    private sealed class Profiles(Guid company):IBusinessCardProfiles {
        public string Email="company@example.test"; public bool LastOwn;
        public Task<BusinessCardDetails>ReadAsync(Guid id,bool own,CancellationToken ct){LastOwn=own;return Task.FromResult(new BusinessCardDetails(company,"Company",own?"Representative":null,own?"Legal company":null,own?"1234567890":null,"Description",own?Email:null,"0900000000","Address",new DateOnly(2020,1,1),true,[new(Guid.NewGuid(),"Services")]));}
    }
    private sealed class Verifier(bool allowed=true):IMeetingParticipantVerifier {public Task<bool>RepresentsAsync(Guid a,Guid c,CancellationToken ct)=>Task.FromResult(allowed);}
    private sealed class Authority:ICompanyAuthority {public bool Active=true;public Task<bool>RefreshAsync(Guid id,CancellationToken ct)=>Task.FromResult(Active);public Task RefreshDirectoryAsync(CancellationToken ct)=>Task.CompletedTask;}
    private sealed class Package:IB2BPackageAccess {public bool Allowed=true;public Task RequireCompanyAsync(Guid id,CancellationToken ct)=>Allowed?Task.CompletedTask:Task.FromException(new RequestFailure(403,"B2B_PACKAGE_DISABLED"));public Task RequireAsync(object r,CancellationToken ct)=>Task.CompletedTask;public Task RequireConversationAsync(Guid c,Guid v,CancellationToken ct)=>Task.CompletedTask;public Task<bool>IsTenantEnabledAsync(Guid t,CancellationToken ct)=>Task.FromResult(Allowed);}
    private sealed class Actor(Guid company,Guid account):ICurrentActor {public Guid?AccountId=>account;public Guid?CompanyId=>company;public string?Role=>"BUSINESS_OWNER";public string?ScopeType=>"COMPANY";public Guid?TenantId=>null;public IReadOnlySet<string>Permissions{get;}=new HashSet<string>();}
}
