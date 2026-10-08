using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Messaging;
using BizConnect.B2BNetworking.Domain;
using Xunit;
namespace BizConnect.B2BNetworking.UnitTests;

public sealed class MessagingTests
{
    [Fact]
    public async Task Messaging_Privacy_And_ReceiptPolicies_AreEnforced()
    {
        // Conversation: Only Connected Participant Opens And Copies Pair
        {
            var a = Guid.NewGuid(); var b = Guid.NewGuid(); var c = Connection.Request(a, b, Now);
            Assert.True(Assert.Throws<MessagingRuleViolation>(() => Conversation.Open(c, a, Now)).Conflict);
            c.Transition(b, "CONNECTED", 0, Now);
            var conversation = Conversation.Open(c, a, Now);
            Assert.Equal(c.CompanyAId, conversation.CompanyAId); Assert.Equal(c.CompanyBId, conversation.CompanyBId);
            Assert.Equal("ACTIVE", conversation.Status);
            Assert.Throws<MessagingRuleViolation>(() => Conversation.Open(c, Guid.NewGuid(), Now));
            c.Transition(a, "CLOSED", 1, Now);
            Assert.Throws<MessagingRuleViolation>(() => Conversation.Open(c, a, Now));
        }
        // Send: Live Relationship Requires Both States And Close Keeps Historical Identity
        {
            MessagingPolicy.RequireLive("ACTIVE", "CONNECTED");
            foreach (var state in new[] { "PENDING", "CLOSED", "BLOCKED", "DECLINED" })
                Assert.True(Assert.Throws<MessagingRuleViolation>(() => MessagingPolicy.RequireLive("ACTIVE", state)).Conflict);
            Assert.Throws<MessagingRuleViolation>(() => MessagingPolicy.RequireLive("CLOSED", "CONNECTED"));
            Assert.Throws<MessagingRuleViolation>(() => MessagingPolicy.RequireLive("ARCHIVED", "CONNECTED"));
            var a = Guid.NewGuid(); var b = Guid.NewGuid(); var connection = Connection.Request(a, b, Now);
            connection.Transition(b, "CONNECTED", 0, Now);
            var c = Conversation.Open(connection, a, Now); var id = c.ConversationId; c.Close();
            Assert.Equal(id, c.ConversationId); Assert.Equal("CLOSED", c.Status);
        }
        // Message Types: Client Cannot Send System Empty Text Or Unattached File
        {
            var c = Guid.NewGuid(); var a = Guid.NewGuid(); var company = Guid.NewGuid();
            var text = Message.Send(c, a, company, "TEXT", "Private text", null, 0, 20, Now);
            Assert.Equal(a, text.SenderAccountId); Assert.Null(text.EditedAt); Assert.Null(text.DeletedAt);
            Assert.Equal("FILE", Message.Send(c, a, company, "FILE", null, null, 1, 20, Now).MessageType);
            foreach (var type in new[] { "SYSTEM", "UNKNOWN" })
                Assert.Throws<MessagingRuleViolation>(() => Message.Send(c, a, company, type, "text", null, 0, 20, Now));
            Assert.Throws<MessagingRuleViolation>(() => Message.Send(c, a, company, "TEXT", " ", null, 0, 20, Now));
            Assert.Throws<MessagingRuleViolation>(() => Message.Send(c, a, company, "TEXT", new string('x', 21), null, 0, 20, Now));
            Assert.Throws<MessagingRuleViolation>(() => Message.Send(c, a, company, "FILE", null, null, 0, 20, Now));
            Assert.Throws<MessagingRuleViolation>(() => Message.Send(c, a, company, "TEXT", "text", null, 1, 20, Now));
        }
        // Reply: Must Belong To Same Conversation And Missing Is Rejected
        {
            var c = Guid.NewGuid(); MessagingPolicy.Reply(c, c);
            Assert.Throws<MessagingRuleViolation>(() => MessagingPolicy.Reply(c, Guid.NewGuid()));
            Assert.Throws<MessagingRuleViolation>(() => MessagingPolicy.Reply(c, null));
        }
        // Receipt: Idempotent Read Implies Delivery And Clock Regression Does Not Reverse Time
        {
            var r = MessageReceipt.Create(Guid.NewGuid(), Guid.NewGuid());
            r.Acknowledge(false, Now); r.Acknowledge(false, Now.AddHours(1));
            Assert.Equal(Now, r.DeliveredAt); Assert.Null(r.ReadAt);
            r.Acknowledge(true, Now.AddMinutes(-1)); Assert.Equal(Now, r.ReadAt);
            r.Acknowledge(true, Now.AddDays(1)); Assert.Equal(Now, r.ReadAt);
            var firstRead = MessageReceipt.Create(Guid.NewGuid(), Guid.NewGuid()); firstRead.Acknowledge(true, Now);
            Assert.Equal(firstRead.DeliveredAt, firstRead.ReadAt);
        }
        // Unread: Opposite Company No Own Read Receipt And Not Deleted
        {
            var company = Guid.NewGuid(); var other = Guid.NewGuid();
            Assert.True(MessagingPolicy.IsUnread(company, other, null, null));
            Assert.False(MessagingPolicy.IsUnread(company, company, null, null));
            Assert.False(MessagingPolicy.IsUnread(company, other, Now, null));
            Assert.False(MessagingPolicy.IsUnread(company, other, null, Now));
        }
        // Private Auth: No Admin Tenant Or Wrong Company Bypass
        {
            var company = Guid.NewGuid(); var actor = new Actor(company);
            Assert.Equal(actor.AccountId, MessagingAuthorization.Owner(actor, company));
            foreach (var role in new[] { "ASSOCIATION_ADMIN", "ASSOCIATION_STAFF", "SUPER_ADMIN" })
            { actor.Role = role; Assert.Equal(403, Assert.Throws<RequestFailure>(() => MessagingAuthorization.Owner(actor, company)).Status); }
            actor.Role = "BUSINESS_OWNER";
            Assert.Equal(403, Assert.Throws<RequestFailure>(() => MessagingAuthorization.Owner(actor, Guid.NewGuid())).Status);
        }
        // Attachment: Storage Unavailable And Invalid Metadata Rejected Guardrails Configurable
        {
            var store = new DeferredPrivateMessageAttachmentStore();
            Assert.Equal(503, (await Assert.ThrowsAsync<RequestFailure>(() => store.VerifyAsync(Guid.NewGuid(), Guid.NewGuid(), [Guid.NewGuid()], default))).Status);
            var valid = new VerifiedAttachment("file.pdf", "private/upload/verified", "application/pdf", 1024, new string('A', 64));
            var file = MessageAttachment.Create(Guid.NewGuid(), valid);
            Assert.Equal(new string('a', 64), file.ChecksumSha256);
            foreach (var invalid in new[] { valid with { FileName = "../secret" }, valid with { ChecksumSha256 = "bad" },
                valid with { ObjectKey = "../private" }, valid with { FileSizeBytes = 0 }, valid with { ContentType = "bad\0type" },
                valid with { ContentType = "not-a-mime-type" } })
                Assert.Throws<MessagingRuleViolation>(() => MessageAttachment.Create(Guid.NewGuid(), invalid));
            new MessagingLimits { MaxContentCharacters = 99, MaxAttachments = 1, MaxAttachmentBytes = 100, AccessLifetimeSeconds = 30 }.Validate();
            Assert.Throws<InvalidOperationException>(() => new MessagingLimits { MaxContentCharacters = 0 }.Validate());
        }
    }

    private static readonly DateTimeOffset Now = new(2026, 10, 7, 13, 0, 0, TimeSpan.Zero);

    private sealed class Actor(Guid company) : ICurrentActor
    {
        public Guid? AccountId { get; } = Guid.NewGuid();
        public Guid? CompanyId => company;
        public string? Role { get; set; } = "BUSINESS_OWNER";
        public string? ScopeType => "COMPANY";
        public Guid? TenantId => null;
        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>();
    }
}
