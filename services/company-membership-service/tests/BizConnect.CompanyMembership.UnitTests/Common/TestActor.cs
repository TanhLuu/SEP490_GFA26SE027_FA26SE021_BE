using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.UnitTests.Common;
public sealed class TestActor : IBusinessActor
{
    public Guid AccountId { get; set; } = TestData.AccountId;
    public bool Authenticated { get; set; } = true;
    public bool SuperAdmin { get; set; } = true;
    public Guid? Company { get; set; } = TestData.CompanyId;
    public Guid? Tenant { get; set; } = TestData.TenantId;
    public bool OwnsCompany { get; set; }
    public List<string> Checks { get; } = [];
    private Task Check(bool allowed,string code) { Checks.Add(code); if (!Authenticated || !allowed) throw new BusinessException(403,code); return Task.CompletedTask; }
    public Task ApplicantAsync(CancellationToken ct) => Check(Authenticated,"APPLICANT_REQUIRED");
    public Task<bool> OwnsCompanyAsync(CancellationToken ct) { Checks.Add("OWNS_COMPANY"); return Task.FromResult(OwnsCompany); }
    public Task SuperAdminAsync(CancellationToken ct) => Check(SuperAdmin,"SUPER_ADMIN_REQUIRED");
    public Task OwnerAsync(Guid company,CancellationToken ct) => Check(Company==company,"COMPANY_OWNER_REQUIRED");
    public Task AssociationAsync(Guid tenant,CancellationToken ct) => Check(Tenant==tenant,"ASSOCIATION_ADMIN_REQUIRED");
    public Task CompanyNameReaderAsync(Guid tenant,CancellationToken ct) => Check(Tenant==tenant,"COMPANY_NAME_READER_REQUIRED");
}
public sealed class FakeTenantValidation : ITargetTenantValidation
{
    public TargetTenantState State { get; set; } = TargetTenantState.ACTIVE;
    public Exception? Failure { get; set; }
    public List<Guid> Checked { get; } = [];
    public Task<TargetTenantState> ValidateAsync(Guid tenant,CancellationToken ct) { Checked.Add(tenant); if (Failure is not null) throw Failure; return Task.FromResult(State); }
}
