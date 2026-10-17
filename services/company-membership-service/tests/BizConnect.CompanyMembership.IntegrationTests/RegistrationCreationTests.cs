using System.Net;
using BizConnect.CompanyMembership.Application.Business;
using Microsoft.EntityFrameworkCore;
using BizConnect.CompanyMembership.Domain.Entities;
using Npgsql;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class RegistrationCreationTests(PostgreSqlFixture fixture)
{
    private static RegistrationInput Input(string tax) => new() {
        TaxId = tax, LegalName = "Company legal name", DisplayName = "Company display name",
        Email = "business@example.test", Phone = "0901234567", Address = "Registered address",
        FoundedDate = new DateOnly(2019, 1, 1), Description = "Company introduction"
    };
    [Fact]
    public async Task ConcurrentCreatesAcrossApiInstancesSerializeByApplicant()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        await using var first = new BusinessApi(database);
        await using var second = new BusinessApi(database);
        var account = Guid.NewGuid();
        var firstToken = first.Iam.Add(account); var secondToken = second.Iam.Add(account);
        async Task<HttpStatusCode> Create(BusinessApi api, string token, string tax)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/business-registrations")
                { Content = System.Net.Http.Json.JsonContent.Create(Input(tax)) };
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            using var response = await api.Client.SendAsync(request);
            return response.StatusCode;
        }
        var outcomes = await Task.WhenAll(Create(first, firstToken, "0123456788"), Create(second, secondToken, "0123456789"));
        Assert.Equal(1, outcomes.Count(x => x == HttpStatusCode.Created));
        Assert.Equal(1, outcomes.Count(x => x == HttpStatusCode.Conflict));
        await using var verify = database.OpenContext();
        Assert.Equal(1, await verify.BusinessRegistrations.CountAsync(x => x.ApplicantAccountId == account));
        Assert.Equal(1, await verify.Companies.CountAsync());
    }

    [Fact]
    public async Task DatabaseRejectsAnotherCompanyForTheSameApplicantWithoutApplicationGuards()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        await using var db = database.OpenContext();
        var applicant = Guid.NewGuid();
        var company = new Company { CompanyId = Guid.NewGuid(), TaxId = "1234567890", LegalName = "First company", DisplayName = "First company" };
        db.AddRange(company, new BusinessRegistration { RegistrationId = Guid.NewGuid(), CompanyId = company.CompanyId, ApplicantAccountId = applicant });
        await db.SaveChangesAsync();
        var second = new Company { CompanyId = Guid.NewGuid(), TaxId = "1234567891", LegalName = "Second company", DisplayName = "Second company" };
        db.AddRange(second, new BusinessRegistration { RegistrationId = Guid.NewGuid(), CompanyId = second.CompanyId, ApplicantAccountId = applicant });
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var postgres = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);
        Assert.Equal("UX_BusinessRegistration_ApplicantAccount", postgres.ConstraintName);
        db.ChangeTracker.Clear();
        Assert.Equal(1, await db.Companies.CountAsync());
        Assert.Equal(1, await db.BusinessRegistrations.CountAsync());
    }
}
