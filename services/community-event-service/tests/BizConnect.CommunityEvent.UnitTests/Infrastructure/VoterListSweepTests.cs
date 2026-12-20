using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Maintenance.Commands.AdvanceCommunityLifecycle;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.CommunityEvent.Infrastructure.External;
using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Contracts.Company.V1;
using BizConnect.Contracts.Platform.V1;
using Google.Protobuf;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Infrastructure;

/// <summary>A session opened ahead of its start takes its voter list in the lifecycle sweep, where nobody is signed in.
/// These tests run the real company-membership client and its gRPC call (answered by a stub HTTP handler), so a lookup
/// that silently requires a user (the bug where every such session was cancelled at its closing time) fails here.</summary>
public sealed class VoterListSweepTests
{
    private sealed class Environment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "community-event-service";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    /// <summary>Answers CheckVotingEligibility like company-membership-service and records what it was sent.</summary>
    private sealed class CompanyMembershipStub(params Guid[] memberships) : HttpMessageHandler
    {
        public List<(string Path, string? Token, CheckVotingEligibilityRequest Request)> Calls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var frame = await request.Content!.ReadAsByteArrayAsync(ct);
            var sent = CheckVotingEligibilityRequest.Parser.ParseFrom(frame.AsSpan(5).ToArray());
            Calls.Add((request.RequestUri!.AbsolutePath, request.Headers.Authorization?.Parameter, sent));
            var reply = new VotingEligibilityResponse { TenantId = sent.TenantId, CriteriaValid = true };
            reply.MembershipIds.AddRange(memberships.Select(id => id.ToString("D")));
            return GrpcReply(reply);
        }
    }

    /// <summary>Answers GetVotingCapability like platform-tenant-service and records the token it was sent.</summary>
    private sealed class PlatformCapabilityStub(bool enabled) : HttpMessageHandler
    {
        public List<(string Path, string? Token)> Calls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var frame = await request.Content!.ReadAsByteArrayAsync(ct);
            var sent = GetCapabilityRequest.Parser.ParseFrom(frame.AsSpan(5).ToArray());
            Calls.Add((request.RequestUri!.AbsolutePath, request.Headers.Authorization?.Parameter));
            return GrpcReply(new CapabilityResponse { TenantId = sent.TenantId, CapabilityCode = "VOTING", IsEnabled = enabled, EvaluatedAt = TestData.Now.ToString("O") });
        }
    }

    private static HttpResponseMessage GrpcReply(IMessage reply)
    {
        var payload = reply.ToByteArray();
        var body = new byte[5 + payload.Length];
        BinaryPrimitives.WriteUInt32BigEndian(body.AsSpan(1, 4), (uint)payload.Length);
        payload.CopyTo(body, 5);
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Version = HttpVersion.Version20, Content = new ByteArrayContent(body) };
        response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
        response.TrailingHeaders.Add("grpc-status", "0");
        return response;
    }

    private static readonly string SigningKey = CreateSigningKey();

    private static string CreateSigningKey()
    {
        using var rsa = RSA.Create(2048);
        return rsa.ExportPkcs8PrivateKeyPem();
    }

    private static IConfiguration Config() => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["CompanyMembership:BaseUrl"] = "https://company.internal/",
        ["CompanyMembership:AllowedAuthority"] = "company.internal",
        ["PlatformCapabilities:BaseUrl"] = "https://platform.internal/",
        ["PlatformCapabilities:AllowedAuthority"] = "platform.internal",
        ["CommunityLookupServiceAuthentication:Issuer"] = "community-event-service",
        ["CommunityLookupServiceAuthentication:KeyId"] = "community-test",
        ["CommunityLookupServiceAuthentication:PrivateKeyPem"] = SigningKey
    }).Build();

    // The sweep has no HTTP request, so the actor is the empty principal SecuritySetup registers outside one.
    private static ClaimsCurrentActor Nobody() => new(new ClaimsPrincipal());

    /// <summary>A private client that signs with a key of its own; it sends its requests through <paramref name="handler"/>.</summary>
    private static CommunityPrivateClient PrivateClient(HttpMessageHandler? handler = null) =>
        new(handler is null ? new HttpClient() : new HttpClient(handler), new HttpContextAccessor(), Config(), new Environment(), Nobody(), TimeProvider.System);

    private static CompanyMembershipClient AnonymousClient(CompanyMembershipStub stub) =>
        new(new HttpClient(stub), new HttpContextAccessor(), Config(), new Environment(), Nobody(), PrivateClient());

    private static PlatformVotingClient AnonymousCapability(PlatformCapabilityStub stub) => new(PrivateClient(stub), new HttpContextAccessor());

    [Fact]
    public async Task EligibilityLookupWithoutSignedInUser_SendsTenantBoundServiceToken()
    {
        var stub = new CompanyMembershipStub(TestData.Membership);

        var ids = await AnonymousClient(stub).ResolveEligibleMembershipsAsync(TestData.Tenant, new(), default);

        Assert.Equal([TestData.Membership], ids);
        var (path, token, request) = Assert.Single(stub.Calls);
        Assert.Equal("/bizconnect.company.v1.CompanyMembershipContextService/CheckVotingEligibility", path);
        Assert.Equal(TestData.Tenant.ToString("D"), request.TenantId);
        var jwt = new JsonWebToken(token);
        Assert.Equal("company-membership-service", Assert.Single(jwt.Audiences));
        Assert.Equal(TestData.Tenant.ToString("D"), jwt.GetClaim("tenant_id").Value);
        Assert.Equal("community.lookup.read", jwt.GetClaim("scope").Value);
    }

    private static (MaintenanceStore Store, VotingStore Voting, VotingSession Session) OpenedAhead()
    {
        var store = new MaintenanceStore();
        var voting = new VotingStore();
        var session = VotingSessionRules.Create(TestData.Tenant, TestData.Account,
            (VotingData.Request() with { OpensAt = TestData.Now.AddHours(1), ClosesAt = TestData.Now.AddHours(3) }).Configuration(), TestData.Now.AddDays(-1));
        Assert.Empty(VotingSessionRules.Open(session, null, TestData.Now));
        voting.Seed(session, snapshot: false);
        store.DueVoting.Add(new(TestData.Tenant, session.VotingSessionId));
        return (store, voting, session);
    }

    [Fact]
    public async Task SessionOpenedAhead_SweepTakesVoterListAtStartWithoutSignedInUser()
    {
        var (store, voting, session) = OpenedAhead();
        var stub = new CompanyMembershipStub(TestData.Membership);
        var platform = new PlatformCapabilityStub(enabled: true);
        var handler = new AdvanceCommunityLifecycleCommandHandler(store, voting, new TestUnit(), store, new TestClock { Now = session.OpensAt },
            NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance, AnonymousClient(stub), AnonymousCapability(platform));

        await handler.Handle(new(), default);

        var (path, token) = Assert.Single(platform.Calls);
        Assert.Equal("/bizconnect.platform.v1.PlatformCapabilityService/GetVotingCapability", path);
        var jwt = new JsonWebToken(token);
        Assert.Equal("platform-tenant-service", Assert.Single(jwt.Audiences));
        Assert.Equal(TestData.Tenant.ToString("D"), jwt.GetClaim("tenant_id").Value);
        Assert.Single(stub.Calls);
        Assert.Equal((VotingSessionStatus.OPEN, session.OpensAt), (voting.Sessions[0].Status, voting.Sessions[0].EligibilitySnapshottedAt));
        Assert.Equal(TestData.Membership, Assert.Single(voting.Eligibility).MembershipId);
    }

    [Fact]
    public async Task SessionOpenedAhead_PackageLostVoting_SweepAsksNoMembershipLookupAndTakesNoList()
    {
        var (store, voting, session) = OpenedAhead();
        var stub = new CompanyMembershipStub(TestData.Membership);
        var unit = new TestUnit();
        var handler = new AdvanceCommunityLifecycleCommandHandler(store, voting, unit, store, new TestClock { Now = session.OpensAt },
            NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance, AnonymousClient(stub), AnonymousCapability(new PlatformCapabilityStub(enabled: false)));

        await handler.Handle(new(), default);

        Assert.Empty(stub.Calls);
        Assert.Empty(voting.Eligibility);
        Assert.Empty(unit.Messages);
        Assert.Equal("VOTING_DISABLED", voting.Sessions[0].EligibilitySnapshotError);
    }
}
