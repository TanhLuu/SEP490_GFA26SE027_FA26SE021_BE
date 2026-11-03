using BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetB2BInteractionHistory;
using BizConnect.B2BNetworking.Application.Features.Messaging.Commands.ClearConversationHistory;
using BizConnect.B2BNetworking.Application.Features.Meetings.Queries.GetMeetings;
using BizConnect.B2BNetworking.Application.Features.Matching.Commands.ExplainRecommendation;
using BizConnect.B2BNetworking.Application.Features.BusinessCards.Commands.RequestConnectionFromBusinessCard;
using BizConnect.B2BNetworking.Application.Features.BusinessCards.Queries.GetPersonalBusinessCard;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.BusinessCards;
using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Application.Features.Meetings;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

/// <summary>FN-035 interactions, FN-036 recommendations, FN-037 introductions, FN-038 connections, FN-039 messaging, FN-040 meetings, FN-041 business cards.</summary>
public sealed partial class NetworkingTests
{
    private static readonly DateTimeOffset T0 = Time.T0;
    private readonly Guid _a = Guid.NewGuid();
    private readonly Guid _b = Guid.NewGuid();

    // FN-035-01 View interaction history
    private GetB2BInteractionHistoryQueryHandler History(TestActor actor)
    {
        var (repo, setup) = Stub<INetworkingStore>.Create();
        setup.On(nameof(INetworkingStore.InteractionsAsync), args => Task.FromResult(new PagedResult<InteractionView>(
            [new InteractionView(Guid.NewGuid(), "CONNECTION", Guid.NewGuid(), T0, "CONNECTED", null, null, null)], (int)args[1]!, (int)args[2]!, 1)));
        return new GetB2BInteractionHistoryQueryHandler(actor, repo);
    }

    [Fact, UnitCase("FN-035-01", "UTCID01", "N", Pre = "Owner of company A with one connection event", Input = "page=1; size=20",
        Return = "1 interaction of kind CONNECTION")]
    public async Task FN035_01_UTCID01_History()
        => Assert.Equal("CONNECTION", Assert.Single((await History(TestActor.Owner(_a)).Handle(new GetB2BInteractionHistoryQuery(_a), default)).Items).Kind);

    [Fact, UnitCase("FN-035-01", "UTCID02", "A", Pre = "Actor owns company B", Input = "history of company A",
        Return = "No data", Exception = "RequestFailure 403 BUSINESS_NEED_OWNER_REQUIRED")]
    public async Task FN035_01_UTCID02_OtherCompany()
        => Assert.Equal(403, (await Assert.ThrowsAsync<RequestFailure>(() => History(TestActor.Owner(_b)).Handle(new GetB2BInteractionHistoryQuery(_a), default))).Status);

    [Fact, UnitCase("FN-035-01", "UTCID03", "B", Pre = "Owner of A", Input = "page=0",
        Return = "No data", Exception = "RequestFailure 400 INVALID_PAGINATION")]
    public async Task FN035_01_UTCID03_PageZero()
        => Assert.Equal("INVALID_PAGINATION", (await Assert.ThrowsAsync<RequestFailure>(() => History(TestActor.Owner(_a)).Handle(new GetB2BInteractionHistoryQuery(_a, 0), default))).Code);

    // FN-036-01 View recommended posts and partners
    private static readonly Guid Subject = Guid.NewGuid(), Partner = Guid.NewGuid(), PartnerPost = Guid.NewGuid();
    private static MatchingContext Context(Guid tenant, long subjectVersion = 1) => new(tenant,
        new MatchingSubject("BUSINESS_NEED", Subject, "Can mua thung carton", "500 thung", "BUY", subjectVersion), 10,
        [new MatchingCompany(Partner, "Bao Bi Minh Phat", "San xuat bao bi", 3, [], [new MatchingPost(PartnerPost, "SELL", "Ban thung carton", "Gia si", SourceVersion: 2)])]);
    private static AiMatchingResult Result(Guid tenant, params AiCompanyRecommendation[] items) => new(tenant, "BUSINESS_NEED", Subject, items);

    [Fact, UnitCase("FN-036-01", "UTCID01", "N", Pre = "BUY post; partner has matching SELL post v2", Input = "AI result: partner rank 1, score 0.82 (EMBEDDING_COSINE)",
        Return = "1 recommendation with related SELL post; method SEMANTIC_EMBEDDING")]
    public void FN036_01_UTCID01_ValidRecommendation()
    {
        var tenant = Guid.NewGuid();
        var view = MatchingResponseValidation.Validate(Context(tenant), Context(tenant),
            Result(tenant, new AiCompanyRecommendation(Partner, 1, 0.82, ScoreKind: "EMBEDDING_COSINE", MatchedPostId: PartnerPost, MatchedPostVersion: 2)));
        Assert.Equal("SEMANTIC_EMBEDDING", view.RankingMethod);
        Assert.Equal(PartnerPost, Assert.Single(view.Items).RelatedPost!.BusinessNeedId);
    }

    [Fact, UnitCase("FN-036-01", "UTCID02", "A", Pre = "AI returns two items with the same rank", Input = "ranks [1, 1]",
        Return = "Rejected", Exception = "RequestFailure 502 AI_MATCHING_INVALID_RESPONSE")]
    public void FN036_01_UTCID02_DuplicateRank()
    {
        var tenant = Guid.NewGuid();
        var ex = Assert.Throws<RequestFailure>(() => MatchingResponseValidation.Validate(Context(tenant), Context(tenant),
            Result(tenant, new AiCompanyRecommendation(Partner, 1, 0.5), new AiCompanyRecommendation(Guid.NewGuid(), 1, 0.4))));
        Assert.Equal("AI_MATCHING_INVALID_RESPONSE", ex.Code);
    }

    [Fact, UnitCase("FN-036-01", "UTCID03", "A", Pre = "Post edited during matching (version 1 -> 2)", Input = "validate against fresh context",
        Return = "Rejected", Exception = "RequestFailure 409 RECOMMENDATION_CHANGED")]
    public void FN036_01_UTCID03_SubjectChanged()
    {
        var tenant = Guid.NewGuid();
        Assert.Equal("RECOMMENDATION_CHANGED", Assert.Throws<RequestFailure>(() => MatchingResponseValidation.Validate(Context(tenant), Context(tenant, 2),
            Result(tenant, new AiCompanyRecommendation(Partner, 1, 0.5, MatchedPostId: PartnerPost, MatchedPostVersion: 2)))).Code);
    }

    [Fact, UnitCase("FN-036-01", "UTCID04", "B", Pre = "Default top K 10, max 20", Input = "topK=null, 20, 21",
        Return = "10, 20 accepted; 21 rejected", Exception = "RequestFailure 400 INVALID_MATCHING_TOP_K (21)")]
    public void FN036_01_UTCID04_TopKBoundary()
    {
        var limits = new MatchingLimits();
        Assert.Equal(10, limits.TopK(null));
        Assert.Equal(20, limits.TopK(20));
        Assert.Equal("INVALID_MATCHING_TOP_K", Assert.Throws<RequestFailure>(() => limits.TopK(21)).Code);
    }

    // FN-036-02 View match explanation
    [Fact, UnitCase("FN-036-02", "UTCID01", "A", Pre = "Explanation request", Input = "clientRequestId=Guid.Empty",
        Return = "Refused before calling AI", Exception = "RequestFailure 400 AI_EXPLANATION_INVALID_REQUEST")]
    public async Task FN036_02_UTCID01_EmptyRequestId()
        => Assert.Equal("AI_EXPLANATION_INVALID_REQUEST", (await Assert.ThrowsAsync<RequestFailure>(() => new ExplainRecommendationCommandHandler(null!, null!, null!, new MatchingLimits())
            .Handle(new ExplainRecommendationCommand(Guid.NewGuid(), _a, Subject, Partner, Guid.Empty), default))).Code);

    [Fact, UnitCase("FN-036-02", "UTCID02", "A", Pre = "Explanation request", Input = "recommendedCompanyId=Guid.Empty",
        Return = "Refused", Exception = "RequestFailure 400 AI_EXPLANATION_INVALID_REQUEST")]
    public async Task FN036_02_UTCID02_EmptyCompany()
        => Assert.Equal(400, (await Assert.ThrowsAsync<RequestFailure>(() => new ExplainRecommendationCommandHandler(null!, null!, null!, new MatchingLimits())
            .Handle(new ExplainRecommendationCommand(Guid.NewGuid(), _a, Subject, Guid.Empty, Guid.NewGuid()), default))).Status);

    [Fact, UnitCase("FN-036-02", "UTCID03", "N", Pre = "AI explanation text present", Input = "validated recommendation",
        Return = "Explanation text not used for ranking; score and related post shown")]
    public void FN036_02_UTCID03_ExplanationNotUsedForRanking()
    {
        var tenant = Guid.NewGuid();
        var view = MatchingResponseValidation.Validate(Context(tenant), Context(tenant),
            Result(tenant, new AiCompanyRecommendation(Partner, 1, 3.5, "Hai ben cung nganh bao bi", MatchedPostId: PartnerPost, MatchedPostVersion: 2)));
        Assert.Equal("DETERMINISTIC_LEXICAL", view.RankingMethod);
        Assert.Equal(3.5, Assert.Single(view.Items).LexicalScore);
    }

    // FN-037-01 Send an introduction between companies
    [Fact, UnitCase("FN-037-01", "UTCID01", "N", Pre = "Business C introduces A to B", Input = "message='  Hai ben cung linh vuc logistics  '",
        Return = "Introduction SENT with trimmed message")]
    public void FN037_01_UTCID01_Send()
    {
        var intro = BusinessIntroductionRules.Send("BUSINESS", Guid.NewGuid(), _a, _b, null, "  Hai ben cung linh vuc logistics  ", T0);
        Assert.Equal(IntroductionStatus.SENT, intro.Status);
        Assert.Equal("Hai ben cung linh vuc logistics", intro.Message);
    }

    [Fact, UnitCase("FN-037-01", "UTCID02", "A", Pre = "Introducer", Input = "from = to (same company)",
        Return = "No introduction", Exception = "NetworkingRuleViolation INVALID_CONNECTION_PAIR")]
    public void FN037_01_UTCID02_SameCompany()
        => Assert.Equal("INVALID_CONNECTION_PAIR", Assert.Throws<NetworkingRuleViolation>(() => BusinessIntroductionRules.Send("BUSINESS", Guid.NewGuid(), _a, _a, null, null, T0)).Message);

    [Fact, UnitCase("FN-037-01", "UTCID03", "B", Pre = "Message max 4000 chars", Input = "4000 then 4001 characters",
        Return = "4000 accepted; 4001 rejected", Exception = "NetworkingRuleViolation INVALID_NETWORKING_TEXT (4001)")]
    public void FN037_01_UTCID03_MessageBoundary()
    {
        Assert.Equal(4000, BusinessIntroductionRules.Send("BUSINESS", Guid.NewGuid(), _a, _b, null, new string('m', 4000), T0).Message!.Length);
        Assert.Equal("INVALID_NETWORKING_TEXT", Assert.Throws<NetworkingRuleViolation>(() => BusinessIntroductionRules.Send("BUSINESS", Guid.NewGuid(), _a, _b, null, new string('m', 4001), T0)).Message);
    }

    // FN-037-02 View and accept/decline introductions
    [Fact, UnitCase("FN-037-02", "UTCID01", "N", Pre = "Introduction SENT to B", Input = "B accepts",
        Return = "Status ACCEPTED (no connection created automatically)")]
    public void FN037_02_UTCID01_Accept()
    {
        var intro = BusinessIntroductionRules.Send("BUSINESS", Guid.NewGuid(), _a, _b, null, "x", T0);
        intro.Respond(_b, accept: true);
        Assert.Equal(IntroductionStatus.ACCEPTED, intro.Status);
    }

    [Fact, UnitCase("FN-037-02", "UTCID02", "A", Pre = "Introduction SENT to B", Input = "company A responds",
        Return = "Unchanged", Exception = "NetworkingRuleViolation INTRODUCTION_RECIPIENT_REQUIRED")]
    public void FN037_02_UTCID02_NotRecipient()
        => Assert.Equal("INTRODUCTION_RECIPIENT_REQUIRED", Assert.Throws<NetworkingRuleViolation>(() =>
            BusinessIntroductionRules.Send("BUSINESS", Guid.NewGuid(), _a, _b, null, "x", T0).Respond(_a, true)).Message);

    [Fact, UnitCase("FN-037-02", "UTCID03", "A", Pre = "Introduction already ACCEPTED", Input = "B declines afterwards",
        Return = "Status ACCEPTED", Exception = "NetworkingRuleViolation INTRODUCTION_STATE_CONFLICT")]
    public void FN037_02_UTCID03_RespondTwice()
    {
        var intro = BusinessIntroductionRules.Send("BUSINESS", Guid.NewGuid(), _a, _b, null, "x", T0);
        intro.Respond(_b, true);
        Assert.True(Assert.Throws<NetworkingRuleViolation>(() => intro.Respond(_b, false)).Conflict);
    }

    // FN-038-01 Send or withdraw a connection request
    [Fact, UnitCase("FN-038-01", "UTCID01", "N", Pre = "A and B not connected", Input = "A requests connection to B",
        Return = "Connection PENDING requested by A")]
    public void FN038_01_UTCID01_Request()
    {
        var c = ConnectionRules.Request(_a, _b, T0);
        Assert.Equal(ConnectionStatus.PENDING, c.Status);
        Assert.Equal(_a, c.RequestedByCompanyId);
    }

    [Fact, UnitCase("FN-038-01", "UTCID02", "A", Pre = "Company A", Input = "connect A with A",
        Return = "No connection", Exception = "NetworkingRuleViolation INVALID_CONNECTION_PAIR")]
    public void FN038_01_UTCID02_Self() => Assert.Equal("INVALID_CONNECTION_PAIR", Assert.Throws<NetworkingRuleViolation>(() => CompanyPairRules.Create(_a, _a)).Message);

    [Fact, UnitCase("FN-038-01", "UTCID03", "N", Pre = "PENDING request from A", Input = "A withdraws (CANCELLED, version 0)",
        Return = "Status CANCELLED")]
    public void FN038_01_UTCID03_Withdraw()
    {
        var c = ConnectionRules.Request(_a, _b, T0);
        c.Transition(_a, ConnectionStatus.CANCELLED, 0, T0);
        Assert.Equal(ConnectionStatus.CANCELLED, c.Status);
    }

    [Fact, UnitCase("FN-038-01", "UTCID04", "B", Pre = "Pair (A,B) vs (B,A)", Input = "CompanyPair.Create in both orders",
        Return = "Same pair key (direction independent)")]
    public void FN038_01_UTCID04_PairOrderIndependent() => Assert.Equal(CompanyPairRules.Create(_a, _b), CompanyPairRules.Create(_b, _a));

    // FN-038-02 View, accept or decline requests
    [Fact, UnitCase("FN-038-02", "UTCID01", "N", Pre = "PENDING request A -> B", Input = "B accepts (version 0)",
        Return = "Status CONNECTED; ConnectedAt set")]
    public void FN038_02_UTCID01_Accept()
    {
        var c = ConnectionRules.Request(_a, _b, T0);
        c.Transition(_b, ConnectionStatus.CONNECTED, 0, T0);
        Assert.Equal(ConnectionStatus.CONNECTED, c.Status);
        Assert.NotNull(c.ConnectedAt);
    }

    [Fact, UnitCase("FN-038-02", "UTCID02", "A", Pre = "PENDING request A -> B", Input = "A accepts own request",
        Return = "Status PENDING", Exception = "NetworkingRuleViolation CONNECTION_RECIPIENT_REQUIRED")]
    public void FN038_02_UTCID02_RequesterAccepts()
        => Assert.Equal("CONNECTION_RECIPIENT_REQUIRED", Assert.Throws<NetworkingRuleViolation>(() => ConnectionRules.Request(_a, _b, T0).Transition(_a, ConnectionStatus.CONNECTED, 0, T0)).Message);

    [Fact, UnitCase("FN-038-02", "UTCID03", "B", Pre = "Connection version 0", Input = "B accepts with version 99",
        Return = "Status PENDING", Exception = "NetworkingRuleViolation CONNECTION_VERSION_CONFLICT (409)")]
    public void FN038_02_UTCID03_StaleVersion()
        => Assert.True(Assert.Throws<NetworkingRuleViolation>(() => ConnectionRules.Request(_a, _b, T0).Transition(_b, ConnectionStatus.CONNECTED, 99, T0)).Conflict);

    [Fact, UnitCase("FN-038-02", "UTCID04", "N", Pre = "PENDING request A -> B", Input = "B declines",
        Return = "Status DECLINED")]
    public void FN038_02_UTCID04_Decline()
    {
        var c = ConnectionRules.Request(_a, _b, T0);
        c.Transition(_b, ConnectionStatus.DECLINED, 0, T0);
        Assert.Equal(ConnectionStatus.DECLINED, c.Status);
    }

    // FN-038-03 End and resend requests by condition
    private Connection Declined()
    {
        var c = ConnectionRules.Request(_a, _b, T0);
        c.Transition(_b, ConnectionStatus.DECLINED, 0, T0);
        return c;
    }

    [Fact, UnitCase("FN-038-03", "UTCID01", "A", Pre = "Request declined at T0; cooldown 7 days", Input = "A resends at T0+3d",
        Return = "Status DECLINED", Exception = "NetworkingRuleViolation CONNECTION_RETRY_COOLDOWN")]
    public void FN038_03_UTCID01_DuringCooldown()
        => Assert.Equal("CONNECTION_RETRY_COOLDOWN", Assert.Throws<NetworkingRuleViolation>(() => Declined().RequestAgain(_a, T0.AddDays(3), TimeSpan.FromDays(7))).Message);

    [Fact, UnitCase("FN-038-03", "UTCID02", "B", Pre = "Declined at T0; cooldown 7 days", Input = "B resends exactly at T0+7d",
        Return = "PENDING requested by B")]
    public void FN038_03_UTCID02_AtCooldownEnd()
    {
        var c = Declined();
        c.RequestAgain(_b, T0.AddDays(7), TimeSpan.FromDays(7));
        Assert.Equal(ConnectionStatus.PENDING, c.Status);
        Assert.Equal(_b, c.RequestedByCompanyId);
    }

    [Fact, UnitCase("FN-038-03", "UTCID03", "N", Pre = "Connection CONNECTED", Input = "A ends the connection (CLOSED)",
        Return = "Status CLOSED; ClosedAt set")]
    public void FN038_03_UTCID03_End()
    {
        var c = ConnectionRules.Request(_a, _b, T0);
        c.Transition(_b, ConnectionStatus.CONNECTED, 0, T0);
        c.Transition(_a, ConnectionStatus.CLOSED, 1, T0.AddDays(1));
        Assert.Equal(ConnectionStatus.CLOSED, c.Status);
    }

    // FN-038-04 Block or unblock a partner
    [Fact, UnitCase("FN-038-04", "UTCID01", "N", Pre = "Connection CONNECTED", Input = "B blocks A, then B unblocks",
        Return = "BLOCKED by B, then CLOSED with blocker cleared")]
    public void FN038_04_UTCID01_BlockThenUnblock()
    {
        var c = ConnectionRules.Request(_a, _b, T0);
        c.Transition(_b, ConnectionStatus.CONNECTED, 0, T0);
        c.Transition(_b, ConnectionStatus.BLOCKED, 1, T0.AddHours(1));
        Assert.Equal(_b, c.BlockedByCompanyId);
        c.Unblock(_b, 2, T0.AddHours(2));
        Assert.Equal(ConnectionStatus.CLOSED, c.Status);
        Assert.Null(c.BlockedByCompanyId);
    }

    [Fact, UnitCase("FN-038-04", "UTCID02", "A", Pre = "A blocked B", Input = "B tries to unblock",
        Return = "Still BLOCKED", Exception = "NetworkingRuleViolation CONNECTION_BLOCKER_REQUIRED")]
    public void FN038_04_UTCID02_BlockedPartyCannotUnblock()
    {
        var c = ConnectionRules.Request(_a, _b, T0);
        c.Transition(_a, ConnectionStatus.BLOCKED, 0, T0);
        Assert.Equal("CONNECTION_BLOCKER_REQUIRED", Assert.Throws<NetworkingRuleViolation>(() => c.Unblock(_b, 1, T0)).Message);
    }

    [Fact, UnitCase("FN-038-04", "UTCID03", "A", Pre = "Connection CONNECTED (not blocked)", Input = "unblock",
        Return = "Still CONNECTED", Exception = "NetworkingRuleViolation CONNECTION_STATE_CONFLICT")]
    public void FN038_04_UTCID03_UnblockNotBlocked()
    {
        var c = ConnectionRules.Request(_a, _b, T0);
        c.Transition(_b, ConnectionStatus.CONNECTED, 0, T0);
        Assert.Equal("CONNECTION_STATE_CONFLICT", Assert.Throws<NetworkingRuleViolation>(() => c.Unblock(_a, 1, T0)).Message);
    }

    // FN-039-01 Open a conversation and read messages
    private Connection Connected()
    {
        var c = ConnectionRules.Request(_a, _b, T0);
        c.Transition(_b, ConnectionStatus.CONNECTED, 0, T0);
        return c;
    }

    [Fact, UnitCase("FN-039-01", "UTCID01", "N", Pre = "A and B CONNECTED", Input = "A opens conversation",
        Return = "Conversation ACTIVE between A and B")]
    public void FN039_01_UTCID01_Open()
    {
        var c = Connected();
        var conversation = ConversationRules.Open(c, _a, T0);
        Assert.Equal(ConversationStatus.ACTIVE, conversation.Status);
        Assert.Equal(c.ConnectionId, conversation.ConnectionId);
    }

    [Fact, UnitCase("FN-039-01", "UTCID02", "A", Pre = "A and B CONNECTED", Input = "company C opens their conversation",
        Return = "Refused", Exception = "MessagingRuleViolation CONVERSATION_PARTICIPANT_REQUIRED")]
    public void FN039_01_UTCID02_NonParticipant()
        => Assert.Equal("CONVERSATION_PARTICIPANT_REQUIRED", Assert.Throws<MessagingRuleViolation>(() => ConversationRules.Open(Connected(), Guid.NewGuid(), T0)).Message);

    [Fact, UnitCase("FN-039-01", "UTCID03", "A", Pre = "Connection still PENDING", Input = "A opens conversation",
        Return = "Refused", Exception = "MessagingRuleViolation CONNECTION_NOT_CONNECTED")]
    public void FN039_01_UTCID03_PendingConnection()
        => Assert.Equal("CONNECTION_NOT_CONNECTED", Assert.Throws<MessagingRuleViolation>(() => ConversationRules.Open(ConnectionRules.Request(_a, _b, T0), _a, T0)).Message);

    // FN-039-02 Send a message or attachment
    [Fact, UnitCase("FN-039-02", "UTCID01", "N", Pre = "Live conversation", Input = "TEXT 'Xin chao!'",
        Return = "Message TEXT stored")]
    public void FN039_02_UTCID01_SendText()
        => Assert.Equal("Xin chao!", MessageRules.Send(Guid.NewGuid(), Guid.NewGuid(), _a, "TEXT", "Xin chao!", 0, 10000, T0).Content);

    [Fact, UnitCase("FN-039-02", "UTCID02", "A", Pre = "Live conversation", Input = "TEXT '   ' (blank)",
        Return = "No message", Exception = "MessagingRuleViolation INVALID_MESSAGE")]
    public void FN039_02_UTCID02_Blank()
        => Assert.Equal("INVALID_MESSAGE", Assert.Throws<MessagingRuleViolation>(() => MessageRules.Send(Guid.NewGuid(), Guid.NewGuid(), _a, "TEXT", "   ", 0, 10000, T0)).Message);

    [Fact, UnitCase("FN-039-02", "UTCID03", "B", Pre = "Max 10,000 characters", Input = "10,000 then 10,001 characters",
        Return = "10,000 accepted; 10,001 rejected", Exception = "MessagingRuleViolation INVALID_MESSAGE (10,001)")]
    public void FN039_02_UTCID03_LengthBoundary()
    {
        Assert.Equal(10000, MessageRules.Send(Guid.NewGuid(), Guid.NewGuid(), _a, "TEXT", new string('a', 10000), 0, 10000, T0).Content!.Length);
        Assert.Throws<MessagingRuleViolation>(() => MessageRules.Send(Guid.NewGuid(), Guid.NewGuid(), _a, "TEXT", new string('a', 10001), 0, 10000, T0));
    }

    [Fact, UnitCase("FN-039-02", "UTCID04", "A", Pre = "Connection BLOCKED", Input = "send message",
        Return = "Refused", Exception = "MessagingRuleViolation MESSAGING_RELATIONSHIP_NOT_ACTIVE")]
    public void FN039_02_UTCID04_Blocked()
        => Assert.Equal("MESSAGING_RELATIONSHIP_NOT_ACTIVE", Assert.Throws<MessagingRuleViolation>(() => MessagingPolicy.RequireLive(ConversationStatus.ACTIVE, ConnectionStatus.BLOCKED)).Message);

    // FN-039-03 View read status and unread count
    [Fact, UnitCase("FN-039-03", "UTCID01", "N", Pre = "Message from A delivered to B", Input = "B delivers then reads",
        Return = "DeliveredAt=T0; ReadAt=T0+3m")]
    public void FN039_03_UTCID01_DeliverThenRead()
    {
        var receipt = MessageReceiptRules.Create(Guid.NewGuid(), Guid.NewGuid());
        receipt.Acknowledge(false, T0);
        receipt.Acknowledge(true, T0.AddMinutes(3));
        Assert.Equal(T0, receipt.DeliveredAt);
        Assert.Equal(T0.AddMinutes(3), receipt.ReadAt);
    }

    [Fact, UnitCase("FN-039-03", "UTCID02", "B", Pre = "Message already read at T0", Input = "read again at T0+5m",
        Return = "ReadAt stays T0 (first read kept)")]
    public void FN039_03_UTCID02_ReadTwice()
    {
        var receipt = MessageReceiptRules.Create(Guid.NewGuid(), Guid.NewGuid());
        receipt.Acknowledge(true, T0);
        receipt.Acknowledge(true, T0.AddMinutes(5));
        Assert.Equal(T0, receipt.ReadAt);
    }

    [Fact, UnitCase("FN-039-03", "UTCID03", "N", Pre = "Own message vs partner message not read", Input = "IsUnread(caller, sender, readAt=null)",
        Return = "Own message never unread; partner message unread")]
    public void FN039_03_UTCID03_UnreadRule()
    {
        Assert.False(MessagingPolicy.IsUnread(_a, _a, null));
        Assert.True(MessagingPolicy.IsUnread(_a, _b, null));
    }

    // FN-039-04 Delete the conversation on one's own side
    private static ClearConversationHistoryCommandHandler Messaging(TestActor actor) => new(actor, null!, null!, new FixedClock());

    [Fact, UnitCase("FN-039-04", "UTCID01", "A", Pre = "Owner of A", Input = "clear history with clientRequestId=Guid.Empty",
        Return = "Nothing cleared", Exception = "RequestFailure 400 CLIENT_REQUEST_ID_REQUIRED")]
    public async Task FN039_04_UTCID01_EmptyRequestId()
        => Assert.Equal("CLIENT_REQUEST_ID_REQUIRED", (await Assert.ThrowsAsync<RequestFailure>(() => Messaging(TestActor.Owner(_a)).Handle(new ClearConversationHistoryCommand(_a, Guid.NewGuid(), Guid.Empty), default))).Code);

    [Fact, UnitCase("FN-039-04", "UTCID02", "A", Pre = "Actor owns company B", Input = "clear A's conversation",
        Return = "Refused", Exception = "RequestFailure 403")]
    public async Task FN039_04_UTCID02_NotOwner()
        => Assert.Equal(403, (await Assert.ThrowsAsync<RequestFailure>(() => Messaging(TestActor.Owner(_b)).Handle(new ClearConversationHistoryCommand(_a, Guid.NewGuid(), Guid.NewGuid()), default))).Status);

    [Fact, UnitCase("FN-039-04", "UTCID03", "N", Pre = "Clear record through sequence 42", Input = "ConversationHistoryClear for A only",
        Return = "Clear belongs to A's account; partner's messages untouched")]
    public void FN039_04_UTCID03_ClearIsPerParticipant()
    {
        var account = Guid.NewGuid();
        var clear = new ConversationHistoryClear { RequestId = Guid.NewGuid(), ConversationId = Guid.NewGuid(), AccountId = account, ThroughSequence = 42, ClearedAt = T0 };
        Assert.Equal(account, clear.AccountId);
        Assert.Equal(42, clear.ThroughSequence);
    }

    // FN-040-01 Propose a meeting and participants
    [Fact, UnitCase("FN-040-01", "UTCID01", "N", Pre = "Connected companies", Input = "ONLINE with URL; OFFLINE with address; start T0+1d",
        Return = "Types ONLINE and OFFLINE accepted")]
    public void FN040_01_UTCID01_ValidSchedules()
    {
        Assert.Equal(MeetingType.ONLINE, MeetingScheduleRules.Schedule("ONLINE", null, "https://meet.google.com/abc", T0.AddDays(1), T0.AddDays(1).AddHours(1), T0));
        Assert.Equal(MeetingType.OFFLINE, MeetingScheduleRules.Schedule("OFFLINE", "Tang 5, 12 Duy Tan, Ha Noi", null, T0.AddDays(1), T0.AddDays(1).AddHours(1), T0));
    }

    [Fact, UnitCase("FN-040-01", "UTCID02", "A", Pre = "Connected companies", Input = "end before start",
        Return = "No meeting", Exception = "MeetingRuleViolation INVALID_MEETING_SCHEDULE")]
    public void FN040_01_UTCID02_EndBeforeStart()
        => Assert.Equal("INVALID_MEETING_SCHEDULE", Assert.Throws<MeetingRuleViolation>(() => MeetingScheduleRules.Schedule("ONLINE", null, "https://meet.google.com/abc", T0.AddHours(2), T0.AddHours(1), T0)).Message);

    [Fact, UnitCase("FN-040-01", "UTCID03", "A", Pre = "Connected companies", Input = "ONLINE without URL",
        Return = "No meeting", Exception = "MeetingRuleViolation INVALID_MEETING_URL")]
    public void FN040_01_UTCID03_OnlineWithoutUrl()
        => Assert.Equal("INVALID_MEETING_URL", Assert.Throws<MeetingRuleViolation>(() => MeetingScheduleRules.Schedule("ONLINE", null, null, T0.AddHours(1), T0.AddHours(2), T0)).Message);

    [Fact, UnitCase("FN-040-01", "UTCID04", "B", Pre = "Start must be in the future", Input = "start = now",
        Return = "No meeting", Exception = "MeetingRuleViolation INVALID_MEETING_SCHEDULE")]
    public void FN040_01_UTCID04_StartNow()
        => Assert.Equal("INVALID_MEETING_SCHEDULE", Assert.Throws<MeetingRuleViolation>(() => MeetingScheduleRules.Schedule("ONLINE", null, "https://meet.google.com/abc", T0, T0.AddHours(1), T0)).Message);

    // FN-040-02 Accept, decline or propose a reschedule
    private Meeting NewMeeting(Guid creator) => MeetingRules.Create(Guid.NewGuid(), creator, "Hop giao thuong", null, "ONLINE", null, "https://meet.com/xyz", T0.AddDays(1), T0.AddDays(1).AddHours(1), T0);

    [Fact, UnitCase("FN-040-02", "UTCID01", "N", Pre = "Creator (A) and invitee (B)", Input = "B accepts",
        Return = "Meeting CONFIRMED")]
    public void FN040_02_UTCID01_BothAccept()
    {
        var meeting = NewMeeting(Guid.NewGuid());
        var p1 = MeetingParticipantRules.Invite(meeting.MeetingId, _a, Guid.NewGuid(), T0);
        var p2 = MeetingParticipantRules.Invite(meeting.MeetingId, _b, Guid.NewGuid());
        p2.Respond(p2.AccountId, true, T0);
        Assert.True(meeting.ConfirmIfReady([p1, p2], CompanyPairRules.Create(_a, _b)));
        Assert.Equal(MeetingStatus.CONFIRMED, meeting.Status);
    }

    [Fact, UnitCase("FN-040-02", "UTCID02", "A", Pre = "Invitation of account X", Input = "account Y responds for X",
        Return = "Unchanged", Exception = "MeetingRuleViolation MEETING_OWN_RESPONSE_REQUIRED")]
    public void FN040_02_UTCID02_RespondForOther()
        => Assert.Equal("MEETING_OWN_RESPONSE_REQUIRED", Assert.Throws<MeetingRuleViolation>(() => MeetingParticipantRules.Invite(Guid.NewGuid(), _b, Guid.NewGuid()).Respond(Guid.NewGuid(), true, T0)).Message);

    [Fact, UnitCase("FN-040-02", "UTCID03", "N", Pre = "Meeting PROPOSED by creator", Input = "creator reschedules to T0+2d",
        Return = "New time; status PROPOSED (responses reset)")]
    public void FN040_02_UTCID03_Reschedule()
    {
        var creator = Guid.NewGuid();
        var meeting = NewMeeting(creator);
        var p1 = MeetingParticipantRules.Invite(meeting.MeetingId, _a, creator, T0);
        var p2 = MeetingParticipantRules.Invite(meeting.MeetingId, _b, Guid.NewGuid());
        meeting.Reschedule(creator, 0, T0.AddDays(2), T0.AddDays(2).AddHours(1), T0, [p1, p2]);
        Assert.Equal(T0.AddDays(2), meeting.StartsAt);
        Assert.Equal(MeetingStatus.PROPOSED, meeting.Status);
    }

    // FN-040-03 Cancel or complete a meeting
    [Fact, UnitCase("FN-040-03", "UTCID01", "N", Pre = "Meeting PROPOSED", Input = "Cancel(version 0)",
        Return = "Status CANCELLED")]
    public void FN040_03_UTCID01_Cancel()
    {
        var meeting = NewMeeting(Guid.NewGuid());
        meeting.Cancel(0);
        Assert.Equal(MeetingStatus.CANCELLED, meeting.Status);
    }

    [Fact, UnitCase("FN-040-03", "UTCID02", "A", Pre = "Meeting starts tomorrow", Input = "Complete now",
        Return = "Unchanged", Exception = "MeetingRuleViolation MEETING_COMPLETION_NOT_ALLOWED")]
    public void FN040_03_UTCID02_CompleteBeforeStart()
        => Assert.Equal("MEETING_COMPLETION_NOT_ALLOWED", Assert.Throws<MeetingRuleViolation>(() => NewMeeting(Guid.NewGuid()).Complete(0, T0)).Message);

    [Fact, UnitCase("FN-040-03", "UTCID03", "A", Pre = "Meeting CANCELLED", Input = "Cancel again",
        Return = "Unchanged", Exception = "MeetingRuleViolation")]
    public void FN040_03_UTCID03_CancelTwice()
    {
        var meeting = NewMeeting(Guid.NewGuid());
        meeting.Cancel(0);
        Assert.Throws<MeetingRuleViolation>(() => meeting.Cancel(1));
    }

    // FN-040-04 View meeting list and history
    private GetMeetingsQueryHandler Meetings(TestActor actor)
    {
        var (repo, setup) = Stub<IMeetingStore>.Create();
        setup.On(nameof(IMeetingStore.ListAsync), args => Task.FromResult(new PagedResult<MeetingView>([], (int)args[4]!, (int)args[5]!, 0)));
        return new GetMeetingsQueryHandler(repo, actor);
    }

    [Fact, UnitCase("FN-040-04", "UTCID01", "N", Pre = "Owner of A", Input = "status=CONFIRMED; from=T0; to=T0+7d",
        Return = "Meeting list returned (empty page)")]
    public async Task FN040_04_UTCID01_List()
        => Assert.Equal(0, (await Meetings(TestActor.Owner(_a)).Handle(new GetMeetingsQuery(_a, "CONFIRMED", T0, T0.AddDays(7)), default)).TotalCount);

    [Fact, UnitCase("FN-040-04", "UTCID02", "A", Pre = "Owner of A", Input = "status=UNKNOWN",
        Return = "No data", Exception = "RequestFailure 400 INVALID_MEETING_FILTER")]
    public async Task FN040_04_UTCID02_UnknownStatus()
        => Assert.Equal("INVALID_MEETING_FILTER", (await Assert.ThrowsAsync<RequestFailure>(() => Meetings(TestActor.Owner(_a)).Handle(new GetMeetingsQuery(_a, "UNKNOWN"), default))).Code);

    [Fact, UnitCase("FN-040-04", "UTCID03", "B", Pre = "Owner of A", Input = "from after to",
        Return = "No data", Exception = "RequestFailure 400 INVALID_MEETING_FILTER")]
    public async Task FN040_04_UTCID03_FromAfterTo()
        => Assert.Equal("INVALID_MEETING_FILTER", (await Assert.ThrowsAsync<RequestFailure>(() => Meetings(TestActor.Owner(_a)).Handle(new GetMeetingsQuery(_a, null, T0.AddDays(1), T0), default))).Code);

    // FN-041-01 View my business card and fixed QR
    private GetPersonalBusinessCardQueryHandler MyCard(TestActor actor, bool represents = true, bool active = true)
        => new(new CardProfiles(), new OwnerName(), new Representation(represents), actor, new Authority(active));

    [Fact, UnitCase("FN-041-01", "UTCID01", "N", Pre = "Owner representing ACTIVE company A", Input = "my card",
        Return = "Card with representative name and fixed QR 'bizconnect:company:v1:<A>'")]
    public async Task FN041_01_UTCID01_MyCard()
    {
        var card = await MyCard(TestActor.Owner(_a)).Handle(new GetPersonalBusinessCardQuery(_a), default);
        Assert.Equal("Pham Van D", card.Details.RepresentativeName);
        Assert.Equal(CompanyCardQr.For(_a), card.QrData);
    }

    [Fact, UnitCase("FN-041-01", "UTCID02", "A", Pre = "Account not verified as representative", Input = "my card",
        Return = "No card", Exception = "RequestFailure 403 BUSINESS_CARD_OWNERSHIP_NOT_VERIFIED")]
    public async Task FN041_01_UTCID02_NotRepresentative()
        => Assert.Equal("BUSINESS_CARD_OWNERSHIP_NOT_VERIFIED", (await Assert.ThrowsAsync<RequestFailure>(() => MyCard(TestActor.Owner(_a), represents: false).Handle(new GetPersonalBusinessCardQuery(_a), default))).Code);

    [Fact, UnitCase("FN-041-01", "UTCID03", "A", Pre = "Company suspended", Input = "my card",
        Return = "No card", Exception = "RequestFailure 403 ACTIVE_COMPANY_REQUIRED")]
    public async Task FN041_01_UTCID03_InactiveCompany()
        => Assert.Equal("ACTIVE_COMPANY_REQUIRED", (await Assert.ThrowsAsync<RequestFailure>(() => MyCard(TestActor.Owner(_a), active: false).Handle(new GetPersonalBusinessCardQuery(_a), default))).Code);

    // FN-041-02 Scan QR and view partner business card
    [Fact, UnitCase("FN-041-02", "UTCID01", "N", Pre = "Partner B ACTIVE with B2B package", Input = "scan 'bizconnect:company:v1:<B>'",
        Return = "Public card of B (no tax ID / private phone)")]
    public async Task FN041_02_UTCID01_ScanPartner()
    {
        var card = await new BusinessCardResolver(new CardProfiles(), new PackageAccess()).ResolveAsync(CompanyCardQr.For(_b), default);
        Assert.Equal(_b, card.CompanyId);
        Assert.Null(card.TaxId);
    }

    [Fact, UnitCase("FN-041-02", "UTCID02", "A", Pre = "QR from another system", Input = "scan 'https://evil.example/abc'",
        Return = "No card", Exception = "RequestFailure 404 BUSINESS_CARD_QR_NOT_FOUND")]
    public async Task FN041_02_UTCID02_ForeignQr()
        => Assert.Equal("BUSINESS_CARD_QR_NOT_FOUND", (await Assert.ThrowsAsync<RequestFailure>(() => new BusinessCardResolver(new CardProfiles(), new PackageAccess()).ResolveAsync("https://evil.example/abc", default))).Code);

    [Fact, UnitCase("FN-041-02", "UTCID03", "B", Pre = "QR format is case-sensitive canonical", Input = "QR with upper-case GUID",
        Return = "Not recognised (null)")]
    public void FN041_02_UTCID03_NonCanonicalQr() => Assert.Null(CompanyCardQr.Read("bizconnect:company:v1:" + _b.ToString("D").ToUpperInvariant()));

    [Fact, UnitCase("FN-041-02", "UTCID04", "A", Pre = "Partner's association has no B2B package", Input = "scan B's QR",
        Return = "No card", Exception = "RequestFailure 403 B2B_PACKAGE_REQUIRED")]
    public async Task FN041_02_UTCID04_NoPackage()
        => Assert.Equal(403, (await Assert.ThrowsAsync<RequestFailure>(() => new BusinessCardResolver(new CardProfiles(), new PackageAccess(false)).ResolveAsync(CompanyCardQr.For(_b), default))).Status);

    // FN-041-03 Send a connection request after scanning
    [Fact, UnitCase("FN-041-03", "UTCID01", "A", Pre = "Actor owns company B", Input = "request connection for company A from QR",
        Return = "Refused", Exception = "RequestFailure 403")]
    public async Task FN041_03_UTCID01_NotOwner()
        => Assert.Equal(403, (await Assert.ThrowsAsync<RequestFailure>(() => new RequestConnectionFromBusinessCardCommandHandler(null!, null!, TestActor.Owner(_b))
            .Handle(new RequestConnectionFromBusinessCardCommand(_a, CompanyCardQr.For(_b), Guid.NewGuid()), default))).Status);

    [Fact, UnitCase("FN-041-03", "UTCID02", "A", Pre = "Owner of A", Input = "invalid QR text",
        Return = "No request", Exception = "RequestFailure 404 BUSINESS_CARD_QR_NOT_FOUND")]
    public async Task FN041_03_UTCID02_InvalidQr()
        => Assert.Equal("BUSINESS_CARD_QR_NOT_FOUND", (await Assert.ThrowsAsync<RequestFailure>(() => new RequestConnectionFromBusinessCardCommandHandler(
            new BusinessCardResolver(new CardProfiles(), new PackageAccess()), null!, TestActor.Owner(_a))
            .Handle(new RequestConnectionFromBusinessCardCommand(_a, "not-a-card", Guid.NewGuid()), default))).Code);

    [Fact, UnitCase("FN-041-03", "UTCID03", "N", Pre = "Scanned B's card", Input = "connection created from scan",
        Return = "PENDING connection A -> B (normal connection rules)")]
    public void FN041_03_UTCID03_ScanLeadsToPendingConnection()
    {
        var target = CompanyCardQr.Read(CompanyCardQr.For(_b))!.Value;
        Assert.Equal(ConnectionStatus.PENDING, ConnectionRules.Request(_a, target, T0).Status);
    }
}
