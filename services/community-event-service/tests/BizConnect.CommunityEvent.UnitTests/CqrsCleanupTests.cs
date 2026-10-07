using System.Text.Json;
using BizConnect.CommunityEvent.Application.CheckIn;
using BizConnect.CommunityEvent.Application.CheckIn.Commands.QrCheckIn;
using BizConnect.CommunityEvent.Application.External;
using BizConnect.CommunityEvent.Application.Voting;
using BizConnect.CommunityEvent.Domain.Voting;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class CqrsCleanupTests
{
    [Fact]
    public void QrDiagnosticStringsRedactSecretsWithoutChangingJsonOrRecordCopies()
    {
        var secret = CheckInSecrets.Generate().Token;
        var request = new QrRequest(secret);
        var receipt = new TokenReceipt(secret, DateTimeOffset.UtcNow);
        var command = new QrCheckInCommand(Guid.NewGuid(), Guid.NewGuid(), request);
        foreach (var value in new object[] { request, receipt, command, request with { }, receipt with { }, command with { } })
        {
            Assert.DoesNotContain(secret, $"{value}");
            Assert.Contains("[REDACTED]", value.ToString());
        }
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Assert.Equal(request, JsonSerializer.Deserialize<QrRequest>(JsonSerializer.Serialize(request, options), options));
        Assert.Equal(receipt, JsonSerializer.Deserialize<TokenReceipt>(JsonSerializer.Serialize(receipt, options), options));
        Assert.Equal(secret, JsonDocument.Parse(JsonSerializer.Serialize(receipt, options)).RootElement.GetProperty("token").GetString());
    }

    [Fact]
    public void VotingPrivacySurfaceAndRemovedBoundariesStayAbsentWhileAiExtensionRemainsDeferred()
    {
        Assert.DoesNotContain(typeof(Ballot).GetProperties(), p => p.Name is
            "AccountId" or "CompanyId" or "MembershipId" or "VoteEligibilityId" or "VoteParticipationId");
        Assert.DoesNotContain(typeof(VotingParticipationDto).GetProperties(), p =>
            p.Name is "SelectedOptionId" or "VotingOptionId" or "BallotId" or "MembershipId");
        var app = typeof(QrCheckInCommand).Assembly;
        Assert.DoesNotContain(app.GetTypes(), t => t.Name is "MembershipContext" or "ICompanyMembershipContextService" or
            "IBillingIntegration" or "ContentService" or "SurveyService" or "VotingService" or "EventService" or
            "RegistrationService" or "CheckInService" or "AttendanceService" or "EventFeeHandler");
        Assert.Equal(typeof(UnavailableAiEventPlanningClient), Assert.Single(app.GetTypes(), t => t.IsClass && typeof(IAiEventPlanningClient).IsAssignableFrom(t)));
    }
}


