using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReplaceMembershipTiersWithPackages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""

ALTER TABLE "MembershipTier" RENAME TO "MembershipPackage";
ALTER TABLE "MembershipTierBenefit" RENAME TO "MembershipPackageBenefit";
DO $$ DECLARE item record; target_name text; BEGIN
 FOR item IN SELECT table_name,column_name FROM information_schema.columns WHERE table_schema='public' AND column_name LIKE '%tier%' LOOP
  EXECUTE format('ALTER TABLE public.%I RENAME COLUMN %I TO %I',item.table_name,item.column_name,replace(item.column_name,'tier','package'));
 END LOOP;
 FOR item IN SELECT c.conname,t.relname FROM pg_constraint c JOIN pg_class t ON t.oid=c.conrelid JOIN pg_namespace n ON n.oid=t.relnamespace
  WHERE n.nspname='public' AND (c.conname LIKE '%Tier%' OR c.conname LIKE '%tier%') LOOP
  target_name := replace(replace(item.conname,'Tier','Package'),'tier','package');
  IF length(target_name)>63 THEN target_name := left(target_name,62)||'~'; END IF;
  EXECUTE format('ALTER TABLE public.%I RENAME CONSTRAINT %I TO %I',item.relname,item.conname,target_name);
 END LOOP;
 FOR item IN SELECT indexname FROM pg_indexes WHERE schemaname='public' AND (indexname LIKE '%Tier%' OR indexname LIKE '%tier%') LOOP
  target_name := replace(replace(item.indexname,'Tier','Package'),'tier','package');
  IF length(target_name)>63 THEN target_name := left(target_name,62)||'~'; END IF;
  EXECUTE format('ALTER INDEX public.%I RENAME TO %I',item.indexname,target_name);
 END LOOP;
END $$;
ALTER TABLE "MembershipChangeRequest" DROP CONSTRAINT "CK_MembershipChangeRequest_request_type";
UPDATE "MembershipChangeRequest" SET request_type=replace(request_type,'TIER','PACKAGE');
ALTER TABLE "MembershipChangeRequest" ADD CONSTRAINT "CK_MembershipChangeRequest_request_type" CHECK (request_type IN ('UPGRADE_PACKAGE','DOWNGRADE_PACKAGE','LEAVE_ASSOCIATION','REACTIVATE'));
UPDATE "OutboxMessage" SET payload=(payload-'membershipTierId')||jsonb_build_object('membershipPackageId',payload->'membershipTierId')
WHERE event_type='company.membership.fee_invoice_requested.v1' AND payload ? 'membershipTierId';

""");
            migrationBuilder.AddColumn<string>(
                name: "benefits",
                table: "MembershipPackage",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "billing_cycle",
                table: "MembershipPackage",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "current_version",
                table: "MembershipPackage",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "current_version_id",
                table: "MembershipPackage",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "price",
                table: "MembershipPackage",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "package_id",
                table: "Membership",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.CreateTable(
                name: "MembershipPackageVersion",
                columns: table => new
                {
                    package_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    package_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    benefits = table.Column<string>(type: "text", nullable: false),
                    price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    billing_cycle = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipPackageVersion", x => x.package_version_id);
                    table.CheckConstraint("CK_PackageVersion_cycle", "billing_cycle IN ('MONTHLY','YEARLY')");
                    table.CheckConstraint("CK_PackageVersion_price", "price > 0");
                    table.ForeignKey(
                        name: "FK_MembershipPackageVersion_MembershipPackage_package_id",
                        column: x => x.package_id,
                        principalTable: "MembershipPackage",
                        principalColumn: "package_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MembershipPackageSubscription",
                columns: table => new
                {
                    subscription_id = table.Column<Guid>(type: "uuid", nullable: false),
                    membership_id = table.Column<Guid>(type: "uuid", nullable: false),
                    package_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    client_request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    billing_invoice_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    due_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipPackageSubscription", x => x.subscription_id);
                    table.CheckConstraint("CK_PackageSubscription_status", "status IN ('PENDING','PAID','VOID')");
                    table.CheckConstraint("CK_PackageSubscription_term", "(status = 'PAID' AND starts_at IS NOT NULL AND ends_at > starts_at) OR (status <> 'PAID' AND starts_at IS NULL AND ends_at IS NULL)");
                    table.ForeignKey(
                        name: "FK_MembershipPackageSubscription_MembershipPackageVersion_pack~",
                        column: x => x.package_version_id,
                        principalTable: "MembershipPackageVersion",
                        principalColumn: "package_version_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MembershipPackageSubscription_Membership_membership_id",
                        column: x => x.membership_id,
                        principalTable: "Membership",
                        principalColumn: "membership_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPackageSubscription_billing_invoice_id",
                table: "MembershipPackageSubscription",
                column: "billing_invoice_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPackageSubscription_membership_id",
                table: "MembershipPackageSubscription",
                column: "membership_id",
                unique: true,
                filter: "status = 'PENDING'");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPackageSubscription_membership_id_client_request_~",
                table: "MembershipPackageSubscription",
                columns: new[] { "membership_id", "client_request_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPackageSubscription_package_version_id",
                table: "MembershipPackageSubscription",
                column: "package_version_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPackageVersion_package_id_version",
                table: "MembershipPackageVersion",
                columns: new[] { "package_id", "version" },
                unique: true);
            migrationBuilder.Sql("""

UPDATE "MembershipPackage" p SET benefits=coalesce((SELECT string_agg(b.benefit_name || CASE WHEN b.description IS NULL THEN '' ELSE ': '||b.description END,E'\n' ORDER BY b.sort_order,b.package_benefit_id) FROM "MembershipPackageBenefit" b WHERE b.package_id=p.package_id),'');

""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
            => throw new NotSupportedException("Package subscriptions cannot be downgraded without an explicit data conversion and backup.");
    }
}
