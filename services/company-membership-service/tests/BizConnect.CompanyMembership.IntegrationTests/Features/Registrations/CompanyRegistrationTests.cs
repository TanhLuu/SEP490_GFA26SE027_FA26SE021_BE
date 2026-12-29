using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.CompanyMembership.IntegrationTests.Common;
using BizConnect.CompanyMembership.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests.Features.Registrations;

[Trait("Flow", "MF02")]
public sealed class CompanyRegistrationTests(PostgreSqlFixture fixture) : MembershipJourneyTestBase(fixture)
{
    private const string Mine = "/api/business-registrations";
    private const string Reviews = "/api/admin/business-registrations";

    [Fact]
    public async Task ApprovedRegistration_ActivatesTheCompany()
    {
        AsApplicant();
        var draft = await CreateAsync();
        var submitted = await SubmitAsync(draft.Id, await UploadAsync(draft));

        AsSuperAdmin();
        await PostAsync($"{Reviews}/{draft.Id}/approve", new { version = submitted });

        Assert.Equal((BusinessRegistrationStatus.APPROVED, CompanyStatus.ACTIVE), await StateAsync(draft.Id));
        using var scope = Factory.Services.CreateScope();
        Assert.Single(await scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>().OutboxMessages
            .Where(x => x.EventType == "BusinessRegistrationApproved" && x.AggregateId == draft.Id).ToListAsync());
    }

    [Fact]
    public async Task RegistrationWithoutTheRequiredCertificate_CannotBeSubmitted()
    {
        AsApplicant();
        var draft = await CreateAsync();

        using var response = await Client.PostAsJsonAsync($"{Mine}/{draft.Id}/submit", new { version = draft.Version });

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "REGISTRATION_DOCUMENTS_REQUIRED");
        Assert.Equal((BusinessRegistrationStatus.DRAFT, CompanyStatus.PENDING_VERIFICATION), await StateAsync(draft.Id));
    }

    [Fact]
    public async Task RegistrationSentBack_IsSubmittedAgainAfterANewDocument()
    {
        var applicant = AsApplicant();
        var draft = await CreateAsync();
        var submitted = await SubmitAsync(draft.Id, await UploadAsync(draft));

        AsSuperAdmin();
        var returned = await PostAsync($"{Reviews}/{draft.Id}/request-more-info", new { version = submitted, reason = "Bản quét thiếu trang 2" });
        Assert.Equal((BusinessRegistrationStatus.NEED_MORE_INFO, CompanyStatus.PENDING_VERIFICATION), await StateAsync(draft.Id));

        As(applicant);
        var version = await UploadAsync((draft.Id, Version(returned)));
        await PostAsync($"{Mine}/{draft.Id}/resubmit", new { version });
        Assert.Equal((BusinessRegistrationStatus.SUBMITTED, CompanyStatus.PENDING_VERIFICATION), await StateAsync(draft.Id));
    }

    private string AsApplicant() => As(TestIamIdentity.Register(new(Guid.NewGuid(), true), (type, id) => new(type, id, [])));

    private async Task<(Guid Id, long Version)> CreateAsync()
    {
        var view = await PostAsync(Mine, new
        {
            taxId = TaxId, legalName = "Công ty TNHH Thử Nghiệm", displayName = "Thử Nghiệm", email = "contact@integration.test", phone = "0901234567",
            address = "12 Nguyễn Huệ, Thành phố Hồ Chí Minh", foundedDate = "2015-05-20", description = "Sản xuất và phân phối hàng tiêu dùng."
        });
        return (view.GetProperty("registration").GetProperty("registrationId").GetGuid(), Version(view));
    }

    private async Task<long> UploadAsync((Guid Id, long Version) registration)
    {
        await ReadAsync(await Client.PostAsync($"{Mine}/{registration.Id}/documents/upload", Certificate(registration.Version)));
        return Version(await Client.GetFromJsonAsync<JsonElement>($"{Mine}/{registration.Id}"));
    }

    private async Task<long> SubmitAsync(Guid id, long version) => Version(await PostAsync($"{Mine}/{id}/submit", new { version }));

    private static long Version(JsonElement view) => view.GetProperty("registration").GetProperty("version").GetInt64();

    private async Task<(BusinessRegistrationStatus, CompanyStatus)> StateAsync(Guid id)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>();
        var registration = await db.Set<BusinessRegistration>().AsNoTracking().SingleAsync(x => x.RegistrationId == id);
        return (registration.Status, (await db.Companies.AsNoTracking().SingleAsync(x => x.CompanyId == registration.CompanyId)).Status);
    }
}
