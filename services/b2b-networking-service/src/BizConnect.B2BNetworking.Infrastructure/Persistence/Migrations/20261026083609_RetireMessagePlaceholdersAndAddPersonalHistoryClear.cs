using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RetireMessagePlaceholdersAndAddPersonalHistoryClear : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Message_Message_ReplyToMessageId",
                table: "Message");

            migrationBuilder.DropIndex(
                name: "IX_Message_ReplyToMessageId",
                table: "Message");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "Message");

            migrationBuilder.DropColumn(
                name: "EditedAt",
                table: "Message");

            migrationBuilder.DropColumn(
                name: "ReplyToMessageId",
                table: "Message");

            migrationBuilder.AddColumn<long>(
                name: "Sequence",
                table: "Message",
                type: "bigint",
                nullable: false,
                defaultValue: 0L)
                .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn);

            migrationBuilder.CreateTable(
                name: "ConversationHistoryClear",
                columns: table => new
                {
                    RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    ConversationId = table.Column<Guid>(type: "uuid", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    ThroughSequence = table.Column<long>(type: "bigint", nullable: false),
                    ClearedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConversationHistoryClear", x => x.RequestId);
                    table.ForeignKey(
                        name: "FK_ConversationHistoryClear_Conversation_ConversationId",
                        column: x => x.ConversationId,
                        principalTable: "Conversation",
                        principalColumn: "ConversationId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Message_ConversationId_Sequence",
                table: "Message",
                columns: new[] { "ConversationId", "Sequence" });

            migrationBuilder.CreateIndex(
                name: "IX_ConversationHistoryClear_AccountId_ConversationId_ThroughSe~",
                table: "ConversationHistoryClear",
                columns: new[] { "AccountId", "ConversationId", "ThroughSequence" });

            migrationBuilder.CreateIndex(
                name: "IX_ConversationHistoryClear_ConversationId",
                table: "ConversationHistoryClear",
                column: "ConversationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ConversationHistoryClear");

            migrationBuilder.DropIndex(
                name: "IX_Message_ConversationId_Sequence",
                table: "Message");

            migrationBuilder.DropColumn(
                name: "Sequence",
                table: "Message");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeletedAt",
                table: "Message",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EditedAt",
                table: "Message",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReplyToMessageId",
                table: "Message",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Message_ReplyToMessageId",
                table: "Message",
                column: "ReplyToMessageId");

            migrationBuilder.AddForeignKey(
                name: "FK_Message_Message_ReplyToMessageId",
                table: "Message",
                column: "ReplyToMessageId",
                principalTable: "Message",
                principalColumn: "MessageId",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
