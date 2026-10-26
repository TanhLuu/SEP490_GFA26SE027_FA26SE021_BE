using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
namespace BizConnect.B2BNetworking.IntegrationTests.PostgreSql;

[Collection("PostgresVerification"), Trait("Category", "PostgresVerification")]
public sealed class PostgresCatalogTests(PostgresFixture fixture)
{
    [Fact]
    public async Task Postgres_MigrationsAndCatalog_AreCanonical()
    {
        await using var database = await fixture.DatabaseAsync(); await using var db = database.Context();
        Assert.Equal(Migrations, await db.Database.GetAppliedMigrationsAsync());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        await db.Database.MigrateAsync();
        Assert.Equal(Migrations, (await Query(database, "SELECT \"MigrationId\" FROM \"__EFMigrationsHistory\" ORDER BY \"MigrationId\"")).Select(x => x[0]));
        Assert.False(db.Database.HasPendingModelChanges());
        // Version comes from the running server, not from binary/image configuration.
        Assert.StartsWith("18.", fixture.ServerVersion); Assert.Contains("PostgreSQL", fixture.FullVersion);
        var tables = await Query(database, "SELECT table_name FROM information_schema.tables WHERE table_schema='public' AND table_type='BASE TABLE' AND table_name<>'__EFMigrationsHistory' ORDER BY table_name");
        Assert.Equal(Tables, tables.Select(x => x[0]));
        var fks = await Query(database, """
            SELECT child.relname, a.attname, pn.nspname, parent.relname, b.attname, c.confdeltype::text
            FROM pg_constraint c JOIN pg_class child ON child.oid=c.conrelid JOIN pg_namespace cn ON cn.oid=child.relnamespace
            JOIN pg_class parent ON parent.oid=c.confrelid JOIN pg_namespace pn ON pn.oid=parent.relnamespace
            JOIN LATERAL unnest(c.conkey) WITH ORDINALITY ca(num,ord) ON true
            JOIN LATERAL unnest(c.confkey) WITH ORDINALITY pa(num,ord) ON pa.ord=ca.ord
            JOIN pg_attribute a ON a.attrelid=child.oid AND a.attnum=ca.num
            JOIN pg_attribute b ON b.attrelid=parent.oid AND b.attnum=pa.num
            WHERE c.contype='f' AND cn.nspname='public' ORDER BY child.relname,a.attname
            """);
        var expected = new[] {
            "BusinessIntroduction.BusinessNeedId>BusinessNeed.BusinessNeedId",
            "BusinessNeed.UnitId>MeasurementUnit.MeasurementUnitId",
            "BusinessNeedScope.BusinessNeedId>BusinessNeed.BusinessNeedId", "ConnectionContext.ConnectionId>Connection.ConnectionId",
            "CompanyCatalogItem.UnitId>MeasurementUnit.MeasurementUnitId",
            "ConnectionHistory.ConnectionId>Connection.ConnectionId", "Conversation.ConnectionId>Connection.ConnectionId", "Meeting.ConnectionId>Connection.ConnectionId",
            "MeetingHistory.MeetingId>Meeting.MeetingId", "MeetingParticipant.MeetingId>Meeting.MeetingId",
            "Message.ConversationId>Conversation.ConversationId", "ConversationHistoryClear.ConversationId>Conversation.ConversationId",
            "MessageAttachment.MessageId>Message.MessageId", "MessageReceipt.MessageId>Message.MessageId",
            "NeedRecommendationFeedback.BusinessNeedId>BusinessNeed.BusinessNeedId",
            "NeedRecommendationFeedback.RecommendedCompanyId>CompanySearchProjection.CompanyId",
            "NeedRecommendationItem.BusinessNeedId>NeedRecommendationSet.BusinessNeedId", "NeedRecommendationItem.TenantId>NeedRecommendationSet.TenantId",
            "NeedRecommendationItem.CompanyId>CompanySearchProjection.CompanyId",
            "NeedRecommendationSet.BusinessNeedId>BusinessNeedScope.BusinessNeedId", "NeedRecommendationSet.TenantId>BusinessNeedScope.TenantId",
            "SavedPost.BusinessNeedId>BusinessNeed.BusinessNeedId" };
        Assert.Equal(expected.Order(), fks.Select(x => x[0] + "." + x[1] + ">" + x[3] + "." + x[4]).Order());
        // Business data is RESTRICT; derived recommendation data deliberately CASCADEs with its subject/company.
        Assert.All(fks, x => { Assert.Equal("public", x[2]); Assert.Equal(DerivedTables.Contains(x[0]) ? "c" : "r", x[5]); Assert.Contains(x[3], Tables); });
        var primary = await Query(database, """
            SELECT t.relname,string_agg(a.attname,',' ORDER BY key.ord)
            FROM pg_index i JOIN pg_class t ON t.oid=i.indrelid JOIN pg_namespace n ON n.oid=t.relnamespace
            JOIN LATERAL unnest(i.indkey) WITH ORDINALITY key(num,ord) ON true
            JOIN pg_attribute a ON a.attrelid=t.oid AND a.attnum=key.num
            WHERE i.indisprimary AND n.nspname='public' GROUP BY t.relname ORDER BY t.relname
            """);
        Assert.Contains(primary, x => x[0] == "CompanyIndustryProjection" && x[1] == "CompanyId,IndustryId");
        Assert.Contains(primary, x => x[0] == "BusinessNeedScope" && x[1] == "BusinessNeedId,TenantId");
        Assert.Contains(primary, x => x[0] == "MessageReceipt" && x[1] == "MessageId,RecipientAccountId");
        Assert.Contains(primary, x => x[0] == "NeedRecommendationSet" && x[1] == "BusinessNeedId,TenantId");
        Assert.Contains(primary, x => x[0] == "NeedRecommendationItem" && x[1] == "BusinessNeedId,TenantId,CompanyId");
        Assert.Contains(primary, x => x[0] == "NeedRecommendationFeedback" && x[1] == "BusinessNeedId,RecommendedCompanyId");
        Assert.Contains(primary, x => x[0] == "AiCandidateSync" && x[1] == "TenantId,CompanyId");
        await File.WriteAllTextAsync(Path.Combine(PostgresFixture.ArtifactDirectory, "catalog-schema.json"),
            JsonSerializer.Serialize(new { tables, fks, primary }, new JsonSerializerOptions { WriteIndented = true }));
        var columns = await Query(database, "SELECT table_name,column_name,data_type,coalesce(character_maximum_length::text,'') FROM information_schema.columns WHERE table_schema='public' ORDER BY table_name,ordinal_position");
        void Type(string table, string column, string type, string length = "") =>
            Assert.Contains(columns, x => x[0] == table && x[1] == column && x[2] == type && x[3] == length);
        foreach (var (table, column) in new[] { ("BusinessNeed","CreatedAt"), ("BusinessNeed","RequiredUntil"), ("Connection","RequestedAt"),
            ("Message","SentAt"), ("Meeting","StartsAt"), ("InboxMessage","OccurredAt"), ("OutboxMessage","OccurredAt") })
            Type(table, column, "timestamp with time zone");
        Type("CompanySearchProjection", "CompanyId", "uuid"); Type("InboxMessage", "Payload", "jsonb"); Type("OutboxMessage", "Payload", "jsonb");
        Type("BusinessNeed", "Version", "bigint"); Type("CompanySearchProjection", "SourceVersion", "bigint");
        Type("MessageAttachment", "FileSizeBytes", "bigint"); Type("InboxMessage", "PayloadVersion", "integer"); Type("OutboxMessage", "RetryCount", "integer");
        foreach (var (table, column, length) in new[] { ("CompanySearchProjection","DisplayName","255"), ("BusinessNeed","Title","250"),
            ("Conversation","Status","20"), ("MessageAttachment","FileName","255"), ("Meeting","Title","250"),
            ("Meeting","MeetingUrl","1000") })
            Type(table, column, "character varying", length);
        Assert.DoesNotContain(columns, x => x[0] == "BusinessCard");
        Assert.DoesNotContain(columns, x => x[0] == "Message" && new[] { "EditedAt", "DeletedAt", "ReplyToMessageId" }.Contains(x[1]));
        Type("Message", "Sequence", "bigint");
        var indexes = await Query(database, """
            SELECT t.relname,ic.relname,i.indisunique::text,i.indisprimary::text,string_agg(a.attname,',' ORDER BY key.ord)
            FROM pg_index i JOIN pg_class t ON t.oid=i.indrelid JOIN pg_namespace n ON n.oid=t.relnamespace
            JOIN pg_class ic ON ic.oid=i.indexrelid JOIN LATERAL unnest(i.indkey) WITH ORDINALITY key(num,ord) ON true
            JOIN pg_attribute a ON a.attrelid=t.oid AND a.attnum=key.num
            WHERE n.nspname='public' GROUP BY t.relname,ic.relname,i.indisunique,i.indisprimary ORDER BY t.relname,ic.relname
            """);
        void Index(string table, string cols, bool unique = false) => Assert.Contains(indexes, x => x[0] == table && x[4] == cols && x[2] == unique.ToString().ToLowerInvariant());
        foreach (var (table, cols) in new[] { ("SavedPost","AccountId,CompanyId,BusinessNeedId"),
            ("Connection","CompanyAId,CompanyBId"), ("Conversation","ConnectionId"), ("MessageReceipt","MessageId,RecipientAccountId"),
            ("MeetingParticipant","MeetingId,AccountId") })
            Index(table, cols, true);
        // Current canonical mappings deliberately use separate single-column indexes for these four tables.
        foreach (var (table, cols) in new[] {
            ("CompanyMembershipProjection","TenantId"), ("CompanyMembershipProjection","CompanyId"), ("InboxMessage","Status"), ("InboxMessage","ReceivedAt"),
            ("OutboxMessage","Status"), ("OutboxMessage","OccurredAt"), ("Connection","Status"), ("ConnectionHistory","ConnectionId,OccurredAt"),
            ("Message","ConversationId,SentAt") }) Index(table, cols);
        Assert.DoesNotContain(indexes, x => x[0] == "ConnectionContext" && x[2] == "true" && x[4].Contains("TenantId"));
        await File.WriteAllTextAsync(Path.Combine(PostgresFixture.ArtifactDirectory, "catalog-columns-indexes.json"),
            JsonSerializer.Serialize(new { columns, indexes }, new JsonSerializerOptions { WriteIndented = true }));
    }

    internal static readonly string[] Tables = ["AiCandidateSync", "BusinessIntroduction", "BusinessNeed", "BusinessNeedScope", "BusinessPostPolicy",
        "CompanyCatalogItem", "CompanyIndustryProjection", "CompanyMembershipProjection", "CompanySearchProjection",
        "Connection", "ConnectionContext", "ConnectionHistory", "Conversation", "ConversationHistoryClear", "InboxMessage", "MeasurementUnit", "Meeting",
        "MeetingHistory", "MeetingParticipant", "Message", "MessageAttachment", "MessageReceipt",
        "NeedRecommendationFeedback", "NeedRecommendationItem", "NeedRecommendationSet",
        "OutboxMessage", "SavedPost"];
    internal static readonly string[] DerivedTables = ["NeedRecommendationFeedback", "NeedRecommendationItem", "NeedRecommendationSet", "SavedPost"];
    internal static readonly string[] Migrations = ["20261007071147_InitialB2BNetworkingFoundation", "20261007073454_AddBusinessNeeds",
        "20261007075901_AddTradeOpportunities", "20261007082539_AddIntroductionsAndConnections", "20261007085428_AddB2BMessaging",
        "20261007092037_AddB2BMeetings", "20261007101307_AddOutcomesAndBusinessCards", "20261012143805_AddPartnerRecommendations", "20261012150105_AddRecommendationSeenAt", "20261012173929_AddRecommendationScoreKind", "20261013020501_MembershipPackagesCompatibility", "20261014184121_UnifyBusinessB2BPosts", "20261015030120_TrackBusinessNeedFirstPublication", "20261015032719_ExcludePrivateBusinessNeedPublication", "20261016053926_RemoveCompanyCapabilitiesAndPrimaryIndustry", "20261016075053_RemoveCompanyProfileVisibility", "20261017074438_AssociationOnlyBusinessPostsAndDelivery",
        "20261018085808_RemoveConnectionOutcomes", "20261018164845_AddBusinessNeedTradeDetailsAndMeasurementUnits",
        "20261019005338_SimplifyBusinessNeedForm", "20261019013601_AddBusinessPostExpiryPolicy",
        "20261020042857_PersistMatchedPostEvidence", "20261021110000_EnableTenantRowSecurity", "20261022041330_AddCompanyCatalog",
        "20261025171700_DropUnusedInboxDiagnostics", "20261026080148_RemoveUnusedBusinessCardPositionTitle", "20261026083609_RetireMessagePlaceholdersAndAddPersonalHistoryClear", "20261026135329_RetireIssuedBusinessCardsForFixedCompanyQr"];
    internal static async Task<List<string[]>> Query(PostgresDatabase database, string sql)
    {
        await using var c = await database.OpenAsync(); await using var cmd = new NpgsqlCommand(sql, c);
        await using var reader = await cmd.ExecuteReaderAsync(); var rows = new List<string[]>();
        while (await reader.ReadAsync())
            rows.Add(Enumerable.Range(0, reader.FieldCount).Select(i => reader.IsDBNull(i) ? "" : reader.GetValue(i).ToString()!).ToArray());
        return rows;
    }

}
