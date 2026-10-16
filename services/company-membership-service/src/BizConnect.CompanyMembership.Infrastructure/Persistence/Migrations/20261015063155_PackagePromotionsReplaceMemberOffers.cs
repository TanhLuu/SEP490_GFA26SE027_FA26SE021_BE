using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PackagePromotionsReplaceMemberOffers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MemberOffer");

            migrationBuilder.AddColumn<decimal>(
                name: "discount_amount",
                table: "MembershipPackageSubscription",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "promotion_id",
                table: "MembershipPackageSubscription",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "promotion_name",
                table: "MembershipPackageSubscription",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "purchase_kind",
                table: "MembershipPackageSubscription",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MembershipPackagePromotion",
                columns: table => new
                {
                    promotion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    package_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    discount_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    discount_value = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    max_discount_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    applies_to_new_purchase = table.Column<bool>(type: "boolean", nullable: false),
                    applies_to_renewal = table.Column<bool>(type: "boolean", nullable: false),
                    starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    redemption_limit = table.Column<int>(type: "integer", nullable: true),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipPackagePromotion", x => x.promotion_id);
                    table.CheckConstraint("CK_PackagePromotion_kind", "applies_to_new_purchase OR applies_to_renewal");
                    table.CheckConstraint("CK_PackagePromotion_limit", "redemption_limit IS NULL OR redemption_limit > 0");
                    table.CheckConstraint("CK_PackagePromotion_period", "ends_at > starts_at");
                    table.CheckConstraint("CK_PackagePromotion_type", "discount_type IN ('PERCENT','AMOUNT')");
                    table.CheckConstraint("CK_PackagePromotion_value", "discount_value > 0 AND (discount_type = 'AMOUNT' OR discount_value < 100) AND (max_discount_amount IS NULL OR (discount_type = 'PERCENT' AND max_discount_amount > 0))");
                    table.ForeignKey(
                        name: "FK_MembershipPackagePromotion_MembershipPackage_package_id",
                        column: x => x.package_id,
                        principalTable: "MembershipPackage",
                        principalColumn: "package_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPackageSubscription_promotion_id",
                table: "MembershipPackageSubscription",
                column: "promotion_id");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PackageSubscription_kind",
                table: "MembershipPackageSubscription",
                sql: "purchase_kind IS NULL OR purchase_kind IN ('NEW_PURCHASE','RENEWAL')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PackageSubscription_promotion",
                table: "MembershipPackageSubscription",
                sql: "discount_amount >= 0 AND ((promotion_id IS NULL AND promotion_name IS NULL AND discount_amount = 0) OR (promotion_id IS NOT NULL AND promotion_name IS NOT NULL AND discount_amount > 0))");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPackagePromotion_package_id",
                table: "MembershipPackagePromotion",
                column: "package_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPackagePromotion_tenant_id_package_id_starts_at",
                table: "MembershipPackagePromotion",
                columns: new[] { "tenant_id", "package_id", "starts_at" });

            migrationBuilder.AddForeignKey(
                name: "FK_MembershipPackageSubscription_MembershipPackagePromotion_pr~",
                table: "MembershipPackageSubscription",
                column: "promotion_id",
                principalTable: "MembershipPackagePromotion",
                principalColumn: "promotion_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MembershipPackageSubscription_MembershipPackagePromotion_pr~",
                table: "MembershipPackageSubscription");

            migrationBuilder.DropTable(
                name: "MembershipPackagePromotion");

            migrationBuilder.DropIndex(
                name: "IX_MembershipPackageSubscription_promotion_id",
                table: "MembershipPackageSubscription");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PackageSubscription_kind",
                table: "MembershipPackageSubscription");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PackageSubscription_promotion",
                table: "MembershipPackageSubscription");

            migrationBuilder.DropColumn(
                name: "discount_amount",
                table: "MembershipPackageSubscription");

            migrationBuilder.DropColumn(
                name: "promotion_id",
                table: "MembershipPackageSubscription");

            migrationBuilder.DropColumn(
                name: "promotion_name",
                table: "MembershipPackageSubscription");

            migrationBuilder.DropColumn(
                name: "purchase_kind",
                table: "MembershipPackageSubscription");

            migrationBuilder.CreateTable(
                name: "MemberOffer",
                columns: table => new
                {
                    member_offer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    created_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    description = table.Column<string>(type: "text", nullable: false),
                    membership_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    title = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    valid_from = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    valid_to = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MemberOffer", x => x.member_offer_id);
                    table.CheckConstraint("CK_MemberOffer_status", "\"status\" IN ('DRAFT', 'ACTIVE', 'EXPIRED', 'ARCHIVED')");
                    table.ForeignKey(
                        name: "FK_MemberOffer_Membership_membership_id",
                        column: x => x.membership_id,
                        principalTable: "Membership",
                        principalColumn: "membership_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MemberOffer_membership_id_status_valid_to",
                table: "MemberOffer",
                columns: new[] { "membership_id", "status", "valid_to" });
        }
    }
}
