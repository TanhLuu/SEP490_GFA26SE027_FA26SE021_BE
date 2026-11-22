using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UnifyBusinessB2BPosts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN
                  IF EXISTS (SELECT 1 FROM "TradeOpportunity" WHERE "Title" NOT LIKE '[DEMO LOCAL 2026-10-13]%') THEN
                    RAISE EXCEPTION 'B2B_LEGACY_OPPORTUNITY_REQUIRES_OWNER_MAPPING';
                  END IF;
                  IF EXISTS (SELECT 1 FROM "BusinessIntroduction" WHERE "IntroducerType" <> 'BUSINESS' AND COALESCE("Message", '') NOT LIKE '[DEMO LOCAL 2026-10-13]%') THEN
                    RAISE EXCEPTION 'B2B_LEGACY_INTRODUCTION_REQUIRES_REVIEW';
                  END IF;
                  IF EXISTS (SELECT 1 FROM "ConnectionContext" c WHERE c."SourceType"='TRADE_OPPORTUNITY' OR
                      c."SourceType"='INTRODUCTION' AND EXISTS (SELECT 1 FROM "BusinessIntroduction" i WHERE i."IntroductionId"=c."SourceRefId" AND i."IntroducerType"<>'BUSINESS')) THEN
                    RAISE EXCEPTION 'B2B_LEGACY_CONNECTION_CONTEXT_REQUIRES_REVIEW';
                  END IF;
                  IF EXISTS (SELECT 1 FROM "BusinessIntroduction" WHERE "IntroducerType"='BUSINESS' AND "TradeOpportunityId" IS NOT NULL) THEN
                    RAISE EXCEPTION 'B2B_BUSINESS_REFERRAL_REQUIRES_POST_MAPPING';
                  END IF;
                  IF EXISTS (SELECT 1 FROM "BusinessNeed" WHERE "NeedType" NOT IN ('BUY','SELL','FIND_SUPPLIER')) THEN
                    RAISE EXCEPTION 'B2B_POST_DIRECTION_REQUIRES_OWNER_CHOICE';
                  END IF;
                END $$;
                CREATE TEMP TABLE b2b_retained_saved_posts ON COMMIT DROP AS
                  SELECT s."SavedOpportunityId", s."AccountId", s."CompanyId", s."ObjectId", s."SavedAt"
                  FROM "SavedOpportunity" s JOIN "BusinessNeed" p ON p."BusinessNeedId"=s."ObjectId"
                  WHERE s."ObjectType"='BUSINESS_NEED';
                DELETE FROM "BusinessIntroduction" WHERE "IntroducerType"<>'BUSINESS';
                UPDATE "BusinessNeed" SET "NeedType"='BUY', "Version"="Version"+1 WHERE "NeedType"='FIND_SUPPLIER';
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_BusinessIntroduction_TradeOpportunity_TradeOpportunityId",
                table: "BusinessIntroduction");

            migrationBuilder.DropTable(
                name: "OpportunityInvitation");

            migrationBuilder.DropTable(
                name: "OpportunityRecommendationItem");

            migrationBuilder.DropTable(
                name: "SavedOpportunity");

            migrationBuilder.DropTable(
                name: "TradeOpportunityRequirement");

            migrationBuilder.DropTable(
                name: "OpportunityRecommendationSet");

            migrationBuilder.DropTable(
                name: "TradeOpportunity");

            migrationBuilder.DropIndex(
                name: "IX_BusinessIntroduction_TradeOpportunityId",
                table: "BusinessIntroduction");

            migrationBuilder.DropColumn(
                name: "TradeOpportunityId",
                table: "BusinessIntroduction");

            migrationBuilder.CreateTable(
                name: "SavedPost",
                columns: table => new
                {
                    SavedPostId = table.Column<Guid>(type: "uuid", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessNeedId = table.Column<Guid>(type: "uuid", nullable: false),
                    SavedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavedPost", x => x.SavedPostId);
                    table.ForeignKey(
                        name: "FK_SavedPost_BusinessNeed_BusinessNeedId",
                        column: x => x.BusinessNeedId,
                        principalTable: "BusinessNeed",
                        principalColumn: "BusinessNeedId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SavedPost_AccountId_CompanyId_BusinessNeedId",
                table: "SavedPost",
                columns: new[] { "AccountId", "CompanyId", "BusinessNeedId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SavedPost_BusinessNeedId",
                table: "SavedPost",
                column: "BusinessNeedId");
            migrationBuilder.Sql("""
                INSERT INTO "SavedPost" ("SavedPostId","AccountId","CompanyId","BusinessNeedId","SavedAt")
                SELECT "SavedOpportunityId","AccountId","CompanyId","ObjectId","SavedAt" FROM b2b_retained_saved_posts;
                UPDATE "NeedRecommendationSet" SET "DirtySince"=now(), "NextAttemptAt"=NULL;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new NotSupportedException("Retired association posts cannot be recreated; restore a database backup to roll back.");
    }
}
