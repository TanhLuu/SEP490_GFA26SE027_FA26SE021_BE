using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;
public sealed class CleanupRegressionTests
{
    private sealed record TenantWrite(Guid TenantId) : IRequest<int>, ITenantMutation;
    private sealed record TenantRead(Guid TenantId) : IRequest<int>;
    [Fact, Trait("Category", "CleanupRegression")]
    public async Task Typed_mutation_is_checked_without_relying_on_its_name()
    {
        var behavior = new TenantOperationalBehavior<TenantWrite, int>(new TenantState(TargetTenantState.NOT_ACTIVE));
        var handled = false;
        var error = await Assert.ThrowsAsync<BusinessException>(() => behavior.Handle(new(Guid.NewGuid()), () =>
        {
            handled = true;
            return Task.FromResult(1);
        }, default));
        Assert.Equal(409, error.Status);
        Assert.False(handled);
    }

    [Fact, Trait("Category", "CleanupRegression")]
    public async Task Read_requests_keep_their_existing_access_path()
    {
        var behavior = new TenantOperationalBehavior<TenantRead, int>(new TenantState(TargetTenantState.NOT_ACTIVE));
        Assert.Equal(7, await behavior.Handle(new(Guid.NewGuid()), () => Task.FromResult(7), default));
    }

    [Fact, Trait("Category", "CleanupRegression")]
    public void Previously_guarded_commands_keep_the_tenant_contract()
    {
        var commands = typeof(TenantOperationalBehavior<, >).Assembly.GetTypes().Where(type => type.Namespace?.StartsWith("BizConnect.CompanyMembership.Application.Features", StringComparison.Ordinal) == true && // Assistant ingress moved from Business; its live access policy is separate from the previously guarded commands.
 type != typeof(BizConnect.CompanyMembership.Application.Features.AiAssistant.Commands.AiAssistant.AiAssistantCommand) && type.Name.EndsWith("Command", StringComparison.Ordinal) && type.GetProperty("TenantId")?.PropertyType == typeof(Guid)).ToArray();
        Assert.NotEmpty(commands);
        Assert.All(commands, type => Assert.True(typeof(ITenantMutation).IsAssignableFrom(type), type.FullName));
    }

    [Fact, Trait("Category", "CleanupRegression")]
    public async Task Verification_queue_fake_preserves_production_review_priority_before_paging()
    {
        ICompanyDataStore store = new MemoryStore();
        var company = new Company
        {
            CompanyId = Guid.NewGuid(),
            DisplayName = "Company",
            LegalName = "Company"
        };
        store.Add(company);
        var now = FixedClock.T0;
        var newest = new CompanyVerificationCase
        {
            CaseId = Guid.NewGuid(),
            CompanyId = company.CompanyId,
            Status = VerificationCaseStatus.AWAITING_OWNER,
            UpdatedAt = now
        };
        var recent = new CompanyVerificationCase
        {
            CaseId = Guid.NewGuid(),
            CompanyId = company.CompanyId,
            Status = VerificationCaseStatus.SUBMITTED,
            SubmittedAt = now.AddDays(-1),
            UpdatedAt = now.AddHours(-1)
        };
        var oldest = new CompanyVerificationCase
        {
            CaseId = Guid.NewGuid(),
            CompanyId = company.CompanyId,
            Status = VerificationCaseStatus.UNDER_REVIEW,
            SubmittedAt = now.AddDays(-2),
            UpdatedAt = now.AddDays(-2)
        };
        store.Add(newest);
        store.Add(recent);
        store.Add(oldest);
        var result = await ((IVerificationStore)store).VerificationCasesAsync(null, null, false, null, now, 1, 2, default);
        Assert.Equal(new[] { oldest.CaseId, recent.CaseId }, result.Items.Select(item => item.CaseId));
        Assert.Equal(3, result.Total);
    }
}
