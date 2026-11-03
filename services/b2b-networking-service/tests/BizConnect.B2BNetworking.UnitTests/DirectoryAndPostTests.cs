using BizConnect.B2BNetworking.Application.Features.Directory.Queries.GetCompanyDirectoryProfile;
using BizConnect.B2BNetworking.Application.Features.Directory.Queries.SearchCompanies;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

/// <summary>FN-032 company directory, FN-033 BUY/SELL posts, FN-034 post discovery, FN-042 measurement units.</summary>
public sealed partial class DirectoryAndPostTests
{
    private static readonly DateTimeOffset T0 = Time.T0;
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _me = Guid.NewGuid();

    private Directory DirectoryWith(bool member = true)
    {
        var directory = new Directory(member);
        directory.Companies.Add(new CompanyView(_me, "My Corp", null, null, []));
        directory.Companies.Add(new CompanyView(Guid.NewGuid(), "Logistics Viet", "Van tai", null, [new IndustryView(Guid.NewGuid(), "Van tai")]));
        directory.Companies.Add(new CompanyView(Guid.NewGuid(), "Bao Bi Minh Phat", null, null, []));
        return directory;
    }

    // FN-032-01 Search companies in the association
    [Fact, UnitCase("FN-032-01", "UTCID01", "N", Pre = "Business owner is an eligible member of T1; 3 member companies", Input = "keyword=null; page=1; size=20",
        Return = "2 other companies (caller excluded)")]
    public async Task FN032_01_UTCID01_SearchMembers()
    {
        var page = await new SearchCompaniesQueryHandler(TestActor.Owner(_me), DirectoryWith()).Handle(new SearchCompaniesQuery(_tenant), default);
        Assert.Equal(2, page.TotalCount);
    }

    [Fact, UnitCase("FN-032-01", "UTCID02", "N", Pre = "Eligible member", Input = "keyword='logistics'",
        Return = "Only Logistics Viet")]
    public async Task FN032_01_UTCID02_SearchByKeyword()
        => Assert.Equal("Logistics Viet", Assert.Single((await new SearchCompaniesQueryHandler(TestActor.Owner(_me), DirectoryWith())
            .Handle(new SearchCompaniesQuery(_tenant, "logistics"), default)).Items).DisplayName);

    [Fact, UnitCase("FN-032-01", "UTCID03", "A", Pre = "Company has no active membership in T1", Input = "search T1",
        Return = "No data", Exception = "RequestFailure 403 ELIGIBLE_TENANT_MEMBERSHIP_REQUIRED")]
    public async Task FN032_01_UTCID03_NotMember()
    {
        var ex = await Assert.ThrowsAsync<RequestFailure>(() => new SearchCompaniesQueryHandler(TestActor.Owner(_me), DirectoryWith(member: false)).Handle(new SearchCompaniesQuery(_tenant), default));
        Assert.Equal("ELIGIBLE_TENANT_MEMBERSHIP_REQUIRED", ex.Code);
    }

    [Fact, UnitCase("FN-032-01", "UTCID04", "B", Pre = "Eligible member", Input = "keyword of 201 characters (max 200)",
        Return = "No data", Exception = "RequestFailure 400 INVALID_SEARCH_FILTER")]
    public async Task FN032_01_UTCID04_KeywordTooLong()
        => Assert.Equal("INVALID_SEARCH_FILTER", (await Assert.ThrowsAsync<RequestFailure>(() => new SearchCompaniesQueryHandler(TestActor.Owner(_me), DirectoryWith())
            .Handle(new SearchCompaniesQuery(_tenant, new string('k', 201)), default))).Code);

    [Fact, UnitCase("FN-032-01", "UTCID05", "A", Pre = "Actor is an association admin (no B2B permission)", Input = "search T1",
        Return = "No data", Exception = "RequestFailure 403 B2B_PERMISSION_CATALOG_DEPENDENCY")]
    public async Task FN032_01_UTCID05_AssociationAdminNoAccess()
    {
        var actor = new TestActor { Role = "ASSOCIATION_ADMIN", ScopeType = "TENANT", TenantId = _tenant };
        Assert.Equal(403, (await Assert.ThrowsAsync<RequestFailure>(() => new SearchCompaniesQueryHandler(actor, DirectoryWith()).Handle(new SearchCompaniesQuery(_tenant), default))).Status);
    }

    // FN-032-02 View partner company profile
    [Fact, UnitCase("FN-032-02", "UTCID01", "N", Pre = "Eligible member; partner Logistics Viet in T1", Input = "profile of Logistics Viet",
        Return = "Profile with industry Van tai")]
    public async Task FN032_02_UTCID01_ViewPartner()
    {
        var directory = DirectoryWith();
        var partner = directory.Companies[1];
        var view = await new GetCompanyDirectoryProfileQueryHandler(TestActor.Owner(_me), directory).Handle(new GetCompanyDirectoryProfileQuery(_tenant, partner.CompanyId), default);
        Assert.Equal("Van tai", Assert.Single(view.Industries).IndustryName);
    }

    [Fact, UnitCase("FN-032-02", "UTCID02", "A", Pre = "Company not in T1 directory", Input = "random company id",
        Return = "No data", Exception = "RequestFailure 404 COMPANY_NOT_FOUND")]
    public async Task FN032_02_UTCID02_UnknownCompany()
        => Assert.Equal("COMPANY_NOT_FOUND", (await Assert.ThrowsAsync<RequestFailure>(() => new GetCompanyDirectoryProfileQueryHandler(TestActor.Owner(_me), DirectoryWith())
            .Handle(new GetCompanyDirectoryProfileQuery(_tenant, Guid.NewGuid()), default))).Code);

    [Fact, UnitCase("FN-032-02", "UTCID03", "A", Pre = "Request without trusted account", Input = "profile query",
        Return = "No data", Exception = "RequestFailure 401 TRUSTED_ACTOR_REQUIRED")]
    public async Task FN032_02_UTCID03_NoActor()
        => Assert.Equal(401, (await Assert.ThrowsAsync<RequestFailure>(() => new GetCompanyDirectoryProfileQueryHandler(new TestActor { AccountId = null }, DirectoryWith())
            .Handle(new GetCompanyDirectoryProfileQuery(_tenant, Guid.NewGuid()), default))).Status);

    // FN-033-01 Compose and edit BUY/SELL posts
    private BusinessNeed Draft(DateTimeOffset? expiresAt = null, string kind = "BUY")
        => BusinessNeedRules.Create(_me, Guid.NewGuid(), new BusinessNeedDetails("Can mua 500 thung carton", "Giao tai Ha Noi trong thang 11", kind), [_tenant], T0, expiresAt);

    [Fact, UnitCase("FN-033-01", "UTCID01", "N", Pre = "Owner; one eligible association scope", Input = "title='Can mua 500 thung carton'; type=BUY; scope=[T1]",
        Return = "Post DRAFT, version 0")]
    public void FN033_01_UTCID01_CreateDraft()
    {
        var need = Draft();
        Assert.Equal(BusinessNeedStatus.DRAFT, need.Status);
        Assert.Equal(0, need.Version);
    }

    [Fact, UnitCase("FN-033-01", "UTCID02", "A", Pre = "Owner", Input = "scopes=[] (no association)",
        Return = "No post", Exception = "BusinessNeedRuleViolation INVALID_NEED_SCOPES")]
    public void FN033_01_UTCID02_NoScope()
        => Assert.Equal("INVALID_NEED_SCOPES", Assert.Throws<BusinessNeedRuleViolation>(() => BusinessNeedPolicy.Validate(new BusinessNeedDetails("Tieu de", "Mo ta", "BUY"), [])).Message);

    [Fact, UnitCase("FN-033-01", "UTCID03", "A", Pre = "Actor is Super Admin", Input = "act as owner of C1",
        Return = "Refused", Exception = "RequestFailure 403 BUSINESS_NEED_OWNER_REQUIRED")]
    public void FN033_01_UTCID03_SuperAdminNotOwner()
        => Assert.Equal("BUSINESS_NEED_OWNER_REQUIRED", Assert.Throws<RequestFailure>(() => BusinessNeedAuthorization.RequireCompanyOwner(TestActor.SuperAdmin(), _me)).Code);

    [Fact, UnitCase("FN-033-01", "UTCID04", "B", Pre = "Post version 0", Input = "CheckVersion(99)",
        Return = "Refused", Exception = "BusinessNeedRuleViolation NEED_VERSION_CONFLICT")]
    public void FN033_01_UTCID04_VersionConflict()
        => Assert.Equal("NEED_VERSION_CONFLICT", Assert.Throws<BusinessNeedRuleViolation>(() => Draft().CheckVersion(99)).Message);

    // FN-033-02 Publish, pause and close posts
    [Fact, UnitCase("FN-033-02", "UTCID01", "N", Pre = "DRAFT post without expiry", Input = "Activate(version=0) at T0",
        Return = "ACTIVE; ExpiresAt = T0 + 30 days (default)")]
    public void FN033_02_UTCID01_PublishDefaultExpiry()
    {
        var need = Draft();
        need.Activate(0, T0);
        Assert.Equal(BusinessNeedStatus.ACTIVE, need.Status);
        Assert.Equal(T0.AddDays(30), need.ExpiresAt);
    }

    [Fact, UnitCase("FN-033-02", "UTCID02", "N", Pre = "ACTIVE post expiring T0+10d", Input = "Pause then Activate again",
        Return = "ACTIVE; expiry unchanged (pausing never extends)")]
    public void FN033_02_UTCID02_PauseResumeKeepsExpiry()
    {
        var need = Draft(T0.AddDays(10));
        need.Activate(0, T0);
        need.Pause(1, T0);
        need.Activate(2, T0);
        Assert.Equal(T0.AddDays(10), need.ExpiresAt);
    }

    [Fact, UnitCase("FN-033-02", "UTCID03", "A", Pre = "Post still DRAFT", Input = "Pause()",
        Return = "Status DRAFT", Exception = "BusinessNeedRuleViolation INVALID_NEED_TRANSITION")]
    public void FN033_02_UTCID03_PauseDraft()
        => Assert.Equal("INVALID_NEED_TRANSITION", Assert.Throws<BusinessNeedRuleViolation>(() => Draft().Pause(0, T0)).Message);

    [Fact, UnitCase("FN-033-02", "UTCID04", "N", Pre = "ACTIVE post", Input = "Close(version=1)",
        Return = "Status CLOSED")]
    public void FN033_02_UTCID04_Close()
    {
        var need = Draft();
        need.Activate(0, T0);
        need.Close(1, T0);
        Assert.Equal(BusinessNeedStatus.CLOSED, need.Status);
    }

    // FN-033-03 View and change the allowed display period
    [Fact, UnitCase("FN-033-03", "UTCID01", "N", Pre = "ACTIVE post expiring T0+5d", Input = "ChangeExpiry(T0+20d) at T0+1d",
        Return = "ExpiresAt = T0+20d; version 2")]
    public void FN033_03_UTCID01_ChangeExpiry()
    {
        var need = Draft(T0.AddDays(5));
        need.Activate(0, T0);
        need.ChangeExpiry(1, T0.AddDays(20), T0.AddDays(1));
        Assert.Equal(T0.AddDays(20), need.ExpiresAt);
    }

    [Fact, UnitCase("FN-033-03", "UTCID02", "B", Pre = "ACTIVE post expiring exactly now", Input = "IsDisplayEnded(ACTIVE, expiresAt=T0, now=T0)",
        Return = "true (auto hidden at expiry)")]
    public void FN033_03_UTCID02_EndedAtExpiry() => Assert.True(BusinessNeedPolicy.IsDisplayEnded(BusinessNeedStatus.ACTIVE, T0, T0));

    [Fact, UnitCase("FN-033-03", "UTCID03", "A", Pre = "Post display already ended yesterday", Input = "ChangeExpiry(T0+30d)",
        Return = "Unchanged", Exception = "BusinessNeedRuleViolation NEED_DISPLAY_ENDED")]
    public void FN033_03_UTCID03_ChangeAfterEnded()
    {
        var need = BusinessNeedRules.Create(_me, Guid.NewGuid(), new BusinessNeedDetails("Tieu de", "Mo ta", "BUY"), [_tenant], T0.AddDays(-31), T0.AddDays(-1));
        need.Activate(0, T0.AddDays(-31));
        Assert.Equal("NEED_DISPLAY_ENDED", Assert.Throws<BusinessNeedRuleViolation>(() => need.ChangeExpiry(1, T0.AddDays(30), T0)).Message);
    }

    [Fact, UnitCase("FN-033-03", "UTCID04", "B", Pre = "ACTIVE post", Input = "new expiry equal to the current time",
        Return = "Unchanged", Exception = "BusinessNeedRuleViolation INVALID_NEED_EXPIRY")]
    public void FN033_03_UTCID04_ExpiryEqualsNow()
    {
        var need = Draft(T0.AddDays(5));
        need.Activate(0, T0);
        Assert.Equal("INVALID_NEED_EXPIRY", Assert.Throws<BusinessNeedRuleViolation>(() => need.ChangeExpiry(1, T0.AddDays(1), T0.AddDays(1))).Message);
    }

    // FN-034-01 Search and filter trade needs
    [Fact, UnitCase("FN-034-01", "UTCID01", "N", Pre = "ACTIVE post, owner active, same association, both members", Input = "CanDiscover(...)",
        Return = "true")]
    public void FN034_01_UTCID01_Discoverable() => Assert.True(BusinessNeedPolicy.CanDiscover(BusinessNeedStatus.ACTIVE, true, true, true, true));

    [Fact, UnitCase("FN-034-01", "UTCID02", "A", Pre = "Post PAUSED", Input = "CanDiscover(PAUSED, ...)",
        Return = "false")]
    public void FN034_01_UTCID02_PausedHidden() => Assert.False(BusinessNeedPolicy.CanDiscover(BusinessNeedStatus.PAUSED, true, true, true, true));

    [Fact, UnitCase("FN-034-01", "UTCID03", "A", Pre = "Post of another association", Input = "CanDiscover(matchingScope=false)",
        Return = "false")]
    public void FN034_01_UTCID03_OtherAssociationHidden() => Assert.False(BusinessNeedPolicy.CanDiscover(BusinessNeedStatus.ACTIVE, true, false, true, true));

    [Fact, UnitCase("FN-034-01", "UTCID04", "B", Pre = "ACTIVE post expired 1 second ago", Input = "EffectiveStatus at T0",
        Return = "Not ACTIVE (expired posts leave search)")]
    public void FN034_01_UTCID04_ExpiredLeavesSearch() => Assert.NotEqual(BusinessNeedStatus.ACTIVE, BusinessNeedPolicy.EffectiveStatus(BusinessNeedStatus.ACTIVE, T0.AddSeconds(-1), T0));

    // FN-034-02 View trade post detail
    [Fact, UnitCase("FN-034-02", "UTCID01", "N", Pre = "ACTIVE post expiring T0+5d", Input = "EffectiveStatus at T0",
        Return = "ACTIVE (detail visible)")]
    public void FN034_02_UTCID01_ActiveVisible() => Assert.Equal(BusinessNeedStatus.ACTIVE, BusinessNeedPolicy.EffectiveStatus(BusinessNeedStatus.ACTIVE, T0.AddDays(5), T0));

    [Fact, UnitCase("FN-034-02", "UTCID02", "A", Pre = "Owner company suspended", Input = "CanDiscover(companyActive=false)",
        Return = "false (detail hidden)")]
    public void FN034_02_UTCID02_SuspendedOwnerHidden() => Assert.False(BusinessNeedPolicy.CanDiscover(BusinessNeedStatus.ACTIVE, false, true, true, true));

    [Fact, UnitCase("FN-034-02", "UTCID03", "A", Pre = "Caller no longer a member", Input = "CanDiscover(callerMember=false)",
        Return = "false")]
    public void FN034_02_UTCID03_FormerMemberHidden() => Assert.False(BusinessNeedPolicy.CanDiscover(BusinessNeedStatus.ACTIVE, true, true, false, true));

    // FN-042-01 Create, edit and delete measurement units
    [Fact, UnitCase("FN-042-01", "UTCID01", "N", Pre = "SA", Input = "name='  Tấn  '; active=true",
        Return = "Unit 'Tấn' with generated code DVT-…")]
    public void FN042_01_UTCID01_Create()
    {
        var unit = MeasurementUnitRules.Create("  Tấn  ", true, T0);
        Assert.Equal("Tấn", unit.Name);
        Assert.StartsWith("DVT-", unit.Code);
    }

    [Fact, UnitCase("FN-042-01", "UTCID02", "B", Pre = "Name max 100 chars", Input = "name of 100 then 101 characters",
        Return = "100 accepted; 101 rejected", Exception = "BusinessNeedRuleViolation INVALID_MEASUREMENT_UNIT (101)")]
    public void FN042_01_UTCID02_NameBoundary()
    {
        Assert.Equal(100, MeasurementUnitRules.Create(new string('k', 100), true, T0).Name.Length);
        Assert.Equal("INVALID_MEASUREMENT_UNIT", Assert.Throws<BusinessNeedRuleViolation>(() => MeasurementUnitRules.Create(new string('k', 101), true, T0)).Message);
    }

    [Fact, UnitCase("FN-042-01", "UTCID03", "A", Pre = "Unit updated once (version 1)", Input = "update with version=0",
        Return = "Unchanged", Exception = "BusinessNeedRuleViolation MEASUREMENT_UNIT_VERSION_CONFLICT")]
    public void FN042_01_UTCID03_StaleVersion()
    {
        var unit = MeasurementUnitRules.Create("Kg", true, T0);
        unit.Update("Kilogram", true, 0, T0.AddMinutes(1));
        Assert.Equal("MEASUREMENT_UNIT_VERSION_CONFLICT", Assert.Throws<BusinessNeedRuleViolation>(() => unit.Update("Kilo", false, 0, T0.AddMinutes(2))).Message);
    }

    [Fact, UnitCase("FN-042-01", "UTCID04", "A", Pre = "Actor is a business owner", Input = "create unit via catalog service",
        Return = "Refused", Exception = "RequestFailure 403 MEASUREMENT_UNIT_ADMIN_REQUIRED")]
    public async Task FN042_01_UTCID04_NotSuperAdmin()
        => Assert.Equal("MEASUREMENT_UNIT_ADMIN_REQUIRED", (await Assert.ThrowsAsync<RequestFailure>(() => new MeasurementUnitCatalog(null!, TestActor.Owner(_me), new FixedClock())
            .SaveAsync(null, new MeasurementUnitInput("Tan"), default))).Code);

    // FN-042-02 Look up and choose measurement units
    private sealed class UnitStore : IMeasurementUnitStore
    {
        public bool? LastActiveFilter;
        public Task<PagedResult<MeasurementUnit>> ListAsync(string? search, bool? active, int page, int pageSize, CancellationToken ct)
        {
            LastActiveFilter = active;
            var units = new[] { MeasurementUnitRules.Create("Tấn", true, T0), MeasurementUnitRules.Create("Kg", true, T0) };
            return Task.FromResult(new PagedResult<MeasurementUnit>(units, page, pageSize, units.Length));
        }
        public Task<MeasurementUnit> SaveAsync(Guid? id, MeasurementUnitInput input, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task DeleteAsync(Guid id, long version, CancellationToken ct) => throw new NotSupportedException();
    }

    [Fact, UnitCase("FN-042-02", "UTCID01", "N", Pre = "Business owner composing a post", Input = "list units (non-admin), active=false requested",
        Return = "Active units only (filter forced to active=true)")]
    public async Task FN042_02_UTCID01_BusinessSeesActiveOnly()
    {
        var repo = new UnitStore();
        var page = await new MeasurementUnitCatalog(repo, TestActor.Owner(_me), new FixedClock()).ListAsync(null, false, 1, 20, false, default);
        Assert.Equal(2, page.TotalCount);
        Assert.True(repo.LastActiveFilter);
    }

    [Fact, UnitCase("FN-042-02", "UTCID02", "B", Pre = "Business owner", Input = "search of 201 characters",
        Return = "No data", Exception = "RequestFailure 400 INVALID_SEARCH")]
    public async Task FN042_02_UTCID02_SearchTooLong()
        => Assert.Equal("INVALID_SEARCH", (await Assert.ThrowsAsync<RequestFailure>(() => new MeasurementUnitCatalog(new UnitStore(), TestActor.Owner(_me), new FixedClock())
            .ListAsync(new string('s', 201), null, 1, 20, false, default))).Code);

    [Fact, UnitCase("FN-042-02", "UTCID03", "A", Pre = "Business owner", Input = "admin list (admin=true)",
        Return = "Refused", Exception = "RequestFailure 403 MEASUREMENT_UNIT_ADMIN_REQUIRED")]
    public async Task FN042_02_UTCID03_AdminListForbidden()
        => Assert.Equal(403, (await Assert.ThrowsAsync<RequestFailure>(() => new MeasurementUnitCatalog(new UnitStore(), TestActor.Owner(_me), new FixedClock())
            .ListAsync(null, null, 1, 20, true, default))).Status);
}
