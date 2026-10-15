using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.CompanyMembership.Application.Features.Community.Queries;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.CompanyMembership.IntegrationTests;
[Collection("PostgreSQL")]
public sealed class CommunityLookupTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task PrivateLookup_ValidatesTenantStatusUnknownTargets_AndFrozenMembershipIdentity()
    {
        await using var database=await fixture.CreateDatabaseAsync();using var signer=new CommunityTestSigner();
        await using var api=new BusinessApi(database,settings:signer.Settings);
        var tenant=Guid.NewGuid();var foreign=Guid.NewGuid();var now=DateTimeOffset.UtcNow;
        await using var db=database.OpenContext();
        MembershipPackage Package(Guid t,ActiveStatus status)=>new(){PackageId=Guid.NewGuid(),TenantId=t,Code=Guid.NewGuid().ToString("N"),Name="Package",Status=status,CreatedAt=now,UpdatedAt=now};
        var package=Package(tenant,ActiveStatus.ACTIVE);var other=Package(foreign,ActiveStatus.ACTIVE);var inactive=Package(tenant,ActiveStatus.INACTIVE);
        var company=new Company{CompanyId=Guid.NewGuid(),TaxId="C_"+Guid.NewGuid().ToString("N"),LegalName="Company",DisplayName="Company",Status=CompanyStatus.ACTIVE,CreatedAt=now,UpdatedAt=now};
        var member=new Membership{MembershipId=Guid.NewGuid(),TenantId=tenant,CompanyId=company.CompanyId,PackageId=package.PackageId,SourceType=MembershipSourceType.ADMIN_IMPORT,Status=MembershipStatus.ACTIVE,StartsAt=now,ActivatedAt=now,CreatedAt=now,UpdatedAt=now};
        db.AddRange(package,other,inactive,company,member);
        await db.SaveChangesAsync();
        api.Client.DefaultRequestHeaders.Authorization=new("Bearer",signer.Token(tenant,"company-membership-service"));
        var route=$"/api/internal/community/tenants/{tenant}";
        TypedTarget[] targets=[new("MEMBERSHIP_PACKAGE",package.PackageId),new("MEMBERSHIP_PACKAGE",other.PackageId),new("MEMBERSHIP_PACKAGE",inactive.PackageId),new("MEMBERSHIP_PACKAGE",Guid.NewGuid()),new("COMPANY",company.CompanyId)];
        var response=await api.Client.PostAsJsonAsync(route+"/targets/validate",targets);Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var result=(await response.Content.ReadFromJsonAsync<TargetValidationResult>())!;
        Assert.Equal(new[]{true,false,false,false,true},result.Targets.Select(x=>x.IsValid));
        var ctx=(await api.Client.GetFromJsonAsync<MembershipContext>(route+$"/companies/{company.CompanyId}/membership-context"))!;
        Assert.True(ctx.ActiveMembership);Assert.Equal(new[]{package.PackageId},ctx.MembershipPackageIds);
        async Task<EligibilityResult> Eligible(Guid selectedPackage)
        { var r=await api.Client.PostAsJsonAsync(route+"/voting-eligibility",new EligibilityInput([selectedPackage]));Assert.Equal(HttpStatusCode.OK,r.StatusCode);return (await r.Content.ReadFromJsonAsync<EligibilityResult>())!; }
        var snapshot=await Eligible(package.PackageId);Assert.True(snapshot.CriteriaValid);Assert.Equal(new[]{member.MembershipId},snapshot.MembershipIds);
        var rejected=await Eligible(other.PackageId);Assert.False(rejected.CriteriaValid);Assert.Empty(rejected.MembershipIds);
        member.Status=MembershipStatus.SUSPENDED;await db.SaveChangesAsync();
        ctx=(await api.Client.GetFromJsonAsync<MembershipContext>(route+$"/companies/{company.CompanyId}/membership-context"))!;
        Assert.False(ctx.ActiveMembership);Assert.Equal(member.MembershipId,ctx.MembershipId);Assert.Empty(ctx.MembershipPackageIds);
        Assert.Empty((await Eligible(package.PackageId)).MembershipIds);Assert.Single(snapshot.MembershipIds);
        Assert.False(db.Database.HasPendingModelChanges());
    }
    [Fact]
    public async Task PrivateLookup_DoesNotAcceptUserTokenOrForeignTenantAndSpoofedHeaders()
    {
        await using var database=await fixture.CreateDatabaseAsync();using var signer=new CommunityTestSigner();await using var api=new BusinessApi(database,settings:signer.Settings);
        var tenant=Guid.NewGuid();var route=$"/api/internal/community/tenants/{tenant}/targets/validate";
        api.Client.DefaultRequestHeaders.Add("X-Role","SUPER_ADMIN");api.Client.DefaultRequestHeaders.Add("X-Tenant",tenant.ToString());
        Assert.Equal(HttpStatusCode.Unauthorized,(await api.Client.PostAsJsonAsync(route,new[]{new TypedTarget("MEMBERSHIP_PACKAGE",Guid.NewGuid())})).StatusCode);
        api.Client.DefaultRequestHeaders.Authorization=new("Bearer",api.Iam.Add(Guid.NewGuid(),role:"SUPER_ADMIN"));
        Assert.Equal(HttpStatusCode.Unauthorized,(await api.Client.PostAsJsonAsync(route,new[]{new TypedTarget("MEMBERSHIP_PACKAGE",Guid.NewGuid())})).StatusCode);
        api.Client.DefaultRequestHeaders.Authorization=new("Bearer",signer.Token(Guid.NewGuid(),"company-membership-service"));
        Assert.Equal(HttpStatusCode.Forbidden,(await api.Client.PostAsJsonAsync(route,new[]{new TypedTarget("MEMBERSHIP_PACKAGE",Guid.NewGuid())})).StatusCode);
    }
}
