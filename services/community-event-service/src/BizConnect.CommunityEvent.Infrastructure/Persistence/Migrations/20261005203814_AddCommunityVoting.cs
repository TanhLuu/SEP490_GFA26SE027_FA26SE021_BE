using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCommunityVoting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "voting_sessions",
                columns: table => new
                {
                    voting_session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    opens_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    closes_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    result_visibility = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    decision_rule = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    threshold_percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    eligibility_snapshotted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_voting_sessions", x => x.voting_session_id);
                    table.CheckConstraint("ck_voting_decision", "(decision_rule IN ('NONE', 'HIGHEST_VOTES', 'SIMPLE_MAJORITY') AND threshold_percent IS NULL) OR (decision_rule = 'SUPERMAJORITY_PERCENT' AND threshold_percent IS NOT NULL AND threshold_percent > 0 AND threshold_percent <= 100)");
                    table.CheckConstraint("ck_voting_status", "status IN ('DRAFT', 'OPEN', 'CLOSED', 'CANCELLED')");
                    table.CheckConstraint("ck_voting_visibility", "result_visibility IN ('INTERNAL_ONLY', 'PUBLISHED_AFTER_CLOSE')");
                    table.CheckConstraint("ck_voting_window", "opens_at < closes_at");
                });

            migrationBuilder.CreateTable(
                name: "vote_eligibilities",
                columns: table => new
                {
                    vote_eligibility_id = table.Column<Guid>(type: "uuid", nullable: false),
                    voting_session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    membership_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_vote_eligibilities", x => x.vote_eligibility_id);
                    table.ForeignKey(
                        name: "FK_vote_eligibilities_voting_sessions_voting_session_id",
                        column: x => x.voting_session_id,
                        principalTable: "voting_sessions",
                        principalColumn: "voting_session_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "voting_options",
                columns: table => new
                {
                    voting_option_id = table.Column<Guid>(type: "uuid", nullable: false),
                    voting_session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    option_text = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_voting_options", x => x.voting_option_id);
                    table.ForeignKey(
                        name: "FK_voting_options_voting_sessions_voting_session_id",
                        column: x => x.voting_session_id,
                        principalTable: "voting_sessions",
                        principalColumn: "voting_session_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "vote_participations",
                columns: table => new
                {
                    vote_participation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    vote_eligibility_id = table.Column<Guid>(type: "uuid", nullable: false),
                    has_voted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    voted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_vote_participations", x => x.vote_participation_id);
                    table.CheckConstraint("ck_vote_participation_state", "(has_voted = false AND voted_at IS NULL) OR (has_voted = true AND voted_at IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_vote_participations_vote_eligibilities_vote_eligibility_id",
                        column: x => x.vote_eligibility_id,
                        principalTable: "vote_eligibilities",
                        principalColumn: "vote_eligibility_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ballots",
                columns: table => new
                {
                    ballot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    voting_session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    voting_option_id = table.Column<Guid>(type: "uuid", nullable: false),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ballots", x => x.ballot_id);
                    table.ForeignKey(
                        name: "FK_ballots_voting_options_voting_option_id",
                        column: x => x.voting_option_id,
                        principalTable: "voting_options",
                        principalColumn: "voting_option_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ballots_voting_sessions_voting_session_id",
                        column: x => x.voting_session_id,
                        principalTable: "voting_sessions",
                        principalColumn: "voting_session_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ballots_session_option",
                table: "ballots",
                columns: new[] { "voting_session_id", "voting_option_id" });

            migrationBuilder.CreateIndex(
                name: "IX_ballots_voting_option_id",
                table: "ballots",
                column: "voting_option_id");

            migrationBuilder.CreateIndex(
                name: "ux_vote_eligibilities_session_membership",
                table: "vote_eligibilities",
                columns: new[] { "voting_session_id", "membership_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_vote_participations_eligibility",
                table: "vote_participations",
                column: "vote_eligibility_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_voting_options_voting_session_id",
                table: "voting_options",
                column: "voting_session_id");

            migrationBuilder.CreateIndex(
                name: "ix_voting_sessions_tenant_status_created_at",
                table: "voting_sessions",
                columns: new[] { "tenant_id", "status", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ballots");

            migrationBuilder.DropTable(
                name: "vote_participations");

            migrationBuilder.DropTable(
                name: "voting_options");

            migrationBuilder.DropTable(
                name: "vote_eligibilities");

            migrationBuilder.DropTable(
                name: "voting_sessions");
        }
    }
}
