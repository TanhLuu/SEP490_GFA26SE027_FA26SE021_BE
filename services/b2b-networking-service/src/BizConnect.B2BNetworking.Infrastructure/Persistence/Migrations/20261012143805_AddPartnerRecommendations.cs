using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPartnerRecommendations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AiCandidateSync",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProjectedVersion = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ProjectedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiCandidateSync", x => new { x.TenantId, x.CompanyId });
                });

            migrationBuilder.CreateTable(
                name: "NeedRecommendationFeedback",
                columns: table => new
                {
                    BusinessNeedId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecommendedCompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    FirstRecommendedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DismissedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NeedRecommendationFeedback", x => new { x.BusinessNeedId, x.RecommendedCompanyId });
                    table.ForeignKey(
                        name: "FK_NeedRecommendationFeedback_BusinessNeed_BusinessNeedId",
                        column: x => x.BusinessNeedId,
                        principalTable: "BusinessNeed",
                        principalColumn: "BusinessNeedId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_NeedRecommendationFeedback_CompanySearchProjection_Recommen~",
                        column: x => x.RecommendedCompanyId,
                        principalTable: "CompanySearchProjection",
                        principalColumn: "CompanyId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "NeedRecommendationSet",
                columns: table => new
                {
                    BusinessNeedId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    DirtySince = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Attempts = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    NextAttemptAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LockedUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastErrorCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    SubjectVersion = table.Column<long>(type: "bigint", nullable: true),
                    CandidateSetVersion = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    AiRecommendationRunId = table.Column<Guid>(type: "uuid", nullable: true),
                    GeneratedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NeedRecommendationSet", x => new { x.BusinessNeedId, x.TenantId });
                    table.ForeignKey(
                        name: "FK_NeedRecommendationSet_BusinessNeedScope_BusinessNeedId_Tena~",
                        columns: x => new { x.BusinessNeedId, x.TenantId },
                        principalTable: "BusinessNeedScope",
                        principalColumns: new[] { "BusinessNeedId", "TenantId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OpportunityRecommendationSet",
                columns: table => new
                {
                    TradeOpportunityId = table.Column<Guid>(type: "uuid", nullable: false),
                    DirtySince = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Attempts = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    NextAttemptAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LockedUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastErrorCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    SubjectVersion = table.Column<long>(type: "bigint", nullable: true),
                    CandidateSetVersion = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    AiRecommendationRunId = table.Column<Guid>(type: "uuid", nullable: true),
                    GeneratedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpportunityRecommendationSet", x => x.TradeOpportunityId);
                    table.ForeignKey(
                        name: "FK_OpportunityRecommendationSet_TradeOpportunity_TradeOpportun~",
                        column: x => x.TradeOpportunityId,
                        principalTable: "TradeOpportunity",
                        principalColumn: "TradeOpportunityId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "NeedRecommendationItem",
                columns: table => new
                {
                    BusinessNeedId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    LexicalScore = table.Column<double>(type: "double precision", nullable: false),
                    CandidateSourceVersion = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NeedRecommendationItem", x => new { x.BusinessNeedId, x.TenantId, x.CompanyId });
                    table.ForeignKey(
                        name: "FK_NeedRecommendationItem_CompanySearchProjection_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "CompanySearchProjection",
                        principalColumn: "CompanyId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_NeedRecommendationItem_NeedRecommendationSet_BusinessNeedId~",
                        columns: x => new { x.BusinessNeedId, x.TenantId },
                        principalTable: "NeedRecommendationSet",
                        principalColumns: new[] { "BusinessNeedId", "TenantId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OpportunityRecommendationItem",
                columns: table => new
                {
                    TradeOpportunityId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    LexicalScore = table.Column<double>(type: "double precision", nullable: false),
                    CandidateSourceVersion = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpportunityRecommendationItem", x => new { x.TradeOpportunityId, x.CompanyId });
                    table.ForeignKey(
                        name: "FK_OpportunityRecommendationItem_CompanySearchProjection_Compa~",
                        column: x => x.CompanyId,
                        principalTable: "CompanySearchProjection",
                        principalColumn: "CompanyId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OpportunityRecommendationItem_OpportunityRecommendationSet_~",
                        column: x => x.TradeOpportunityId,
                        principalTable: "OpportunityRecommendationSet",
                        principalColumn: "TradeOpportunityId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_NeedRecommendationFeedback_RecommendedCompanyId",
                table: "NeedRecommendationFeedback",
                column: "RecommendedCompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_NeedRecommendationItem_CompanyId",
                table: "NeedRecommendationItem",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_NeedRecommendationSet_DirtySince",
                table: "NeedRecommendationSet",
                column: "DirtySince");

            migrationBuilder.CreateIndex(
                name: "IX_OpportunityRecommendationItem_CompanyId",
                table: "OpportunityRecommendationItem",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_OpportunityRecommendationSet_DirtySince",
                table: "OpportunityRecommendationSet",
                column: "DirtySince");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AiCandidateSync");

            migrationBuilder.DropTable(
                name: "NeedRecommendationFeedback");

            migrationBuilder.DropTable(
                name: "NeedRecommendationItem");

            migrationBuilder.DropTable(
                name: "OpportunityRecommendationItem");

            migrationBuilder.DropTable(
                name: "NeedRecommendationSet");

            migrationBuilder.DropTable(
                name: "OpportunityRecommendationSet");
        }
    }
}
