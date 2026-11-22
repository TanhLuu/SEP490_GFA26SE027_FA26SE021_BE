using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.AssociationMigrations
{
    /// <inheritdoc />
    /// <summary>Association schema of company-membership: association tables only; platform-wide tables stay in public and
    /// are referenced there. Applied to each t_&lt;tenant&gt; schema with its own history table.</summary>
    public partial class InitialAssociationSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AssociationKnowledgeDocument",
                columns: table => new
                {
                    document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    original_file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    original_file_content = table.Column<byte[]>(type: "bytea", nullable: true),
                    detected_file_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    character_count = table.Column<int>(type: "integer", nullable: false),
                    page_count = table.Column<int>(type: "integer", nullable: true),
                    source_version = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    failure_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    uploaded_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssociationKnowledgeDocument", x => x.document_id);
                    table.CheckConstraint("CK_KnowledgeDocument_status", "status IN ('PROCESSING','ACTIVE','FAILED','INACTIVE')");
                });

            migrationBuilder.CreateTable(
                name: "MembershipPackage",
                columns: table => new
                {
                    package_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false),
                    name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    billing_cycle = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    current_version = table.Column<int>(type: "integer", nullable: false),
                    current_version_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipPackage", x => x.package_id);
                    table.CheckConstraint("CK_MembershipPackage_payable_price", "price IS NULL OR (price BETWEEN 1000 AND 50000000 AND price = round(price,0))");
                    table.CheckConstraint("CK_MembershipPackage_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
                });

            migrationBuilder.CreateTable(
                name: "Membership",
                columns: table => new
                {
                    membership_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    package_id = table.Column<Guid>(type: "uuid", nullable: true),
                    source_type = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    source_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    starts_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    ends_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    activated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    billing_invoice_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Membership", x => x.membership_id);
                    table.CheckConstraint("CK_Membership_source_type", "\"source_type\" IN ('APPLICATION', 'INVITATION', 'ADMIN_IMPORT')");
                    table.CheckConstraint("CK_Membership_status", "\"status\" IN ('PENDING_FEE', 'ACTIVE', 'SUSPENDED', 'EXPIRED', 'CANCELLED')");
                    table.ForeignKey(
                        name: "FK_Membership_Company_company_id",
                        column: x => x.company_id,
                        principalSchema: "public",
                        principalTable: "Company",
                        principalColumn: "company_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Membership_MembershipPackage_package_id",
                        column: x => x.package_id,
                        principalTable: "MembershipPackage",
                        principalColumn: "package_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MembershipInvitation",
                columns: table => new
                {
                    invitation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    proposed_package_id = table.Column<Guid>(type: "uuid", nullable: true),
                    invited_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    responded_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    responded_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipInvitation", x => x.invitation_id);
                    table.CheckConstraint("CK_MembershipInvitation_status", "\"status\" IN ('PENDING', 'ACCEPTED', 'DECLINED', 'CANCELLED', 'EXPIRED')");
                    table.ForeignKey(
                        name: "FK_MembershipInvitation_Company_company_id",
                        column: x => x.company_id,
                        principalSchema: "public",
                        principalTable: "Company",
                        principalColumn: "company_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MembershipInvitation_MembershipPackage_proposed_package_id",
                        column: x => x.proposed_package_id,
                        principalTable: "MembershipPackage",
                        principalColumn: "package_id",
                        onDelete: ReferentialAction.Restrict);
                });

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
                    table.CheckConstraint("CK_PackagePromotion_whole_money", "(discount_type <> 'AMOUNT' OR discount_value = round(discount_value,0)) AND (max_discount_amount IS NULL OR max_discount_amount = round(max_discount_amount,0))");
                    table.ForeignKey(
                        name: "FK_MembershipPackagePromotion_MembershipPackage_package_id",
                        column: x => x.package_id,
                        principalTable: "MembershipPackage",
                        principalColumn: "package_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MembershipPackageVersion",
                columns: table => new
                {
                    package_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    package_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    billing_cycle = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipPackageVersion", x => x.package_version_id);
                    table.CheckConstraint("CK_PackageVersion_cycle", "billing_cycle IN ('MONTHLY','YEARLY')");
                    table.CheckConstraint("CK_PackageVersion_payable_price", "price BETWEEN 1000 AND 50000000 AND price = round(price,0)");
                    table.CheckConstraint("CK_PackageVersion_price", "price > 0");
                    table.ForeignKey(
                        name: "FK_MembershipPackageVersion_MembershipPackage_package_id",
                        column: x => x.package_id,
                        principalTable: "MembershipPackage",
                        principalColumn: "package_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MembershipHistory",
                columns: table => new
                {
                    history_id = table.Column<Guid>(type: "uuid", nullable: false),
                    membership_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false),
                    from_status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true),
                    to_status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true),
                    to_package_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reason = table.Column<string>(type: "text", nullable: true),
                    changed_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipHistory", x => x.history_id);
                    table.CheckConstraint("CK_MembershipHistory_from_status", "\"from_status\" IN ('PENDING_FEE', 'ACTIVE', 'SUSPENDED', 'EXPIRED', 'CANCELLED')");
                    table.CheckConstraint("CK_MembershipHistory_to_status", "\"to_status\" IN ('PENDING_FEE', 'ACTIVE', 'SUSPENDED', 'EXPIRED', 'CANCELLED')");
                    table.ForeignKey(
                        name: "FK_MembershipHistory_MembershipPackage_to_package_id",
                        column: x => x.to_package_id,
                        principalTable: "MembershipPackage",
                        principalColumn: "package_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MembershipHistory_Membership_membership_id",
                        column: x => x.membership_id,
                        principalTable: "Membership",
                        principalColumn: "membership_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MembershipApplication",
                columns: table => new
                {
                    application_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    invitation_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    submitted_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    reviewed_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reviewed_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    decision_reason = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipApplication", x => x.application_id);
                    table.CheckConstraint("CK_MembershipApplication_status", "\"status\" IN ('DRAFT', 'SUBMITTED', 'APPROVED', 'REJECTED', 'WITHDRAWN')");
                    table.ForeignKey(
                        name: "FK_MembershipApplication_Company_company_id",
                        column: x => x.company_id,
                        principalSchema: "public",
                        principalTable: "Company",
                        principalColumn: "company_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MembershipApplication_MembershipInvitation_invitation_id",
                        column: x => x.invitation_id,
                        principalTable: "MembershipInvitation",
                        principalColumn: "invitation_id",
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
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    purchase_kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    promotion_id = table.Column<Guid>(type: "uuid", nullable: true),
                    promotion_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    discount_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipPackageSubscription", x => x.subscription_id);
                    table.CheckConstraint("CK_PackageSubscription_kind", "purchase_kind IS NULL OR purchase_kind IN ('NEW_PURCHASE','RENEWAL')");
                    table.CheckConstraint("CK_PackageSubscription_promotion", "discount_amount >= 0 AND ((promotion_id IS NULL AND promotion_name IS NULL AND discount_amount = 0) OR (promotion_id IS NOT NULL AND promotion_name IS NOT NULL AND discount_amount > 0))");
                    table.CheckConstraint("CK_PackageSubscription_status", "status IN ('PENDING','PAID','VOID')");
                    table.CheckConstraint("CK_PackageSubscription_term", "(status = 'PAID' AND starts_at IS NOT NULL AND ends_at IS NOT NULL AND ends_at > starts_at) OR (status <> 'PAID' AND starts_at IS NULL AND ends_at IS NULL)");
                    table.ForeignKey(
                        name: "FK_MembershipPackageSubscription_MembershipPackagePromotion_pr~",
                        column: x => x.promotion_id,
                        principalTable: "MembershipPackagePromotion",
                        principalColumn: "promotion_id",
                        onDelete: ReferentialAction.Restrict);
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

            migrationBuilder.CreateTable(
                name: "MembershipPackageVersionBenefit",
                columns: table => new
                {
                    package_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    benefit_code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    limit_value = table.Column<long>(type: "bigint", nullable: true),
                    included = table.Column<bool>(type: "boolean", nullable: false),
                    measure_kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    reset_period = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipPackageVersionBenefit", x => new { x.package_version_id, x.benefit_code });
                    table.CheckConstraint("CK_VersionBenefit_limit", "limit_value IS NULL OR limit_value >= 0");
                    table.ForeignKey(
                        name: "FK_MembershipPackageVersionBenefit_MembershipBenefitDefinition~",
                        column: x => x.benefit_code,
                        principalSchema: "public",
                        principalTable: "MembershipBenefitDefinition",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MembershipPackageVersionBenefit_MembershipPackageVersion_pa~",
                        column: x => x.package_version_id,
                        principalTable: "MembershipPackageVersion",
                        principalColumn: "package_version_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MembershipBenefitUsage",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    membership_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subscription_id = table.Column<Guid>(type: "uuid", nullable: false),
                    benefit_code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    period_start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    period_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    quantity = table.Column<long>(type: "bigint", nullable: false),
                    requested_quantity = table.Column<long>(type: "bigint", nullable: false),
                    source_service = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    source_reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    operation_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    releases_usage_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_release_tombstone = table.Column<bool>(type: "boolean", nullable: false),
                    allowed = table.Column<bool>(type: "boolean", nullable: false),
                    denial_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    limit_snapshot = table.Column<long>(type: "bigint", nullable: true),
                    used_snapshot = table.Column<long>(type: "bigint", nullable: false),
                    remaining_snapshot = table.Column<long>(type: "bigint", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipBenefitUsage", x => x.id);
                    table.CheckConstraint("CK_BenefitUsage_period", "period_end IS NULL OR period_end > period_start");
                    table.CheckConstraint("CK_BenefitUsage_quantity", "requested_quantity > 0 AND used_snapshot >= 0 AND (limit_snapshot IS NULL OR limit_snapshot >= 0)");
                    table.ForeignKey(
                        name: "FK_MembershipBenefitUsage_MembershipBenefitDefinition_benefit_~",
                        column: x => x.benefit_code,
                        principalSchema: "public",
                        principalTable: "MembershipBenefitDefinition",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MembershipBenefitUsage_MembershipBenefitUsage_releases_usag~",
                        column: x => x.releases_usage_id,
                        principalTable: "MembershipBenefitUsage",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MembershipBenefitUsage_MembershipPackageSubscription_subscr~",
                        column: x => x.subscription_id,
                        principalTable: "MembershipPackageSubscription",
                        principalColumn: "subscription_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MembershipBenefitUsage_Membership_membership_id",
                        column: x => x.membership_id,
                        principalTable: "Membership",
                        principalColumn: "membership_id",
                        onDelete: ReferentialAction.Restrict);
                });




            migrationBuilder.CreateIndex(
                name: "IX_AssociationKnowledgeDocument_tenant_id_status",
                table: "AssociationKnowledgeDocument",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_Membership_company_id",
                table: "Membership",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "IX_Membership_package_id",
                table: "Membership",
                column: "package_id");

            migrationBuilder.CreateIndex(
                name: "IX_Membership_tenant_id_company_id",
                table: "Membership",
                columns: new[] { "tenant_id", "company_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Membership_tenant_id_status",
                table: "Membership",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_MembershipApplication_company_id",
                table: "MembershipApplication",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipApplication_invitation_id",
                table: "MembershipApplication",
                column: "invitation_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MembershipBenefitUsage_benefit_code",
                table: "MembershipBenefitUsage",
                column: "benefit_code");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipBenefitUsage_idempotency_key",
                table: "MembershipBenefitUsage",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MembershipBenefitUsage_membership_id_benefit_code_period_st~",
                table: "MembershipBenefitUsage",
                columns: new[] { "membership_id", "benefit_code", "period_start" });

            migrationBuilder.CreateIndex(
                name: "IX_MembershipBenefitUsage_operation_key_created_at",
                table: "MembershipBenefitUsage",
                columns: new[] { "operation_key", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_MembershipBenefitUsage_releases_usage_id",
                table: "MembershipBenefitUsage",
                column: "releases_usage_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MembershipBenefitUsage_subscription_id",
                table: "MembershipBenefitUsage",
                column: "subscription_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipHistory_membership_id_occurred_at",
                table: "MembershipHistory",
                columns: new[] { "membership_id", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "IX_MembershipHistory_to_package_id",
                table: "MembershipHistory",
                column: "to_package_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipInvitation_company_id",
                table: "MembershipInvitation",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipInvitation_proposed_package_id",
                table: "MembershipInvitation",
                column: "proposed_package_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipInvitation_tenant_id_company_id_status",
                table: "MembershipInvitation",
                columns: new[] { "tenant_id", "company_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPackage_tenant_id_code",
                table: "MembershipPackage",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPackagePromotion_package_id",
                table: "MembershipPackagePromotion",
                column: "package_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPackagePromotion_tenant_id_package_id_starts_at",
                table: "MembershipPackagePromotion",
                columns: new[] { "tenant_id", "package_id", "starts_at" });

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
                name: "IX_MembershipPackageSubscription_promotion_id",
                table: "MembershipPackageSubscription",
                column: "promotion_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPackageVersion_package_id_version",
                table: "MembershipPackageVersion",
                columns: new[] { "package_id", "version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPackageVersionBenefit_benefit_code",
                table: "MembershipPackageVersionBenefit",
                column: "benefit_code");

            // Row-level security inside the association schema too (defence in depth; same block as public).
            migrationBuilder.Sql("""
                DO $$
                DECLARE
                    item record;
                    predicate text;
                BEGIN
                    FOR item IN
                        SELECT c.table_name, c.column_name, c.is_nullable = 'YES' AS nullable
                        FROM information_schema.columns c
                        JOIN information_schema.tables t ON t.table_schema = c.table_schema AND t.table_name = c.table_name AND t.table_type = 'BASE TABLE'
                        WHERE c.table_schema = current_schema() AND c.column_name IN ('tenant_id', 'TenantId') AND c.data_type = 'uuid'
                        ORDER BY c.table_name
                    LOOP
                        predicate := format($f$coalesce(current_setting('app.tenant_scope', true), '') <> 'tenant' OR %I = nullif(current_setting('app.tenant_id', true), '')::uuid$f$, item.column_name)
                            || CASE WHEN item.nullable THEN format($f$ OR %I IS NULL$f$, item.column_name) ELSE '' END;
                        EXECUTE format('ALTER TABLE %I ENABLE ROW LEVEL SECURITY', item.table_name);
                        EXECUTE format('ALTER TABLE %I FORCE ROW LEVEL SECURITY', item.table_name);
                        EXECUTE format('DROP POLICY IF EXISTS bizconnect_tenant_isolation ON %I', item.table_name);
                        EXECUTE format('CREATE POLICY bizconnect_tenant_isolation ON %I USING (%s) WITH CHECK (%s)', item.table_name, predicate, predicate);
                    END LOOP;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AssociationKnowledgeDocument");

            migrationBuilder.DropTable(
                name: "MembershipApplication");

            migrationBuilder.DropTable(
                name: "MembershipBenefitUsage");

            migrationBuilder.DropTable(
                name: "MembershipHistory");

            migrationBuilder.DropTable(
                name: "MembershipPackageVersionBenefit");

            migrationBuilder.DropTable(
                name: "MembershipInvitation");

            migrationBuilder.DropTable(
                name: "MembershipPackageSubscription");

            migrationBuilder.DropTable(
                name: "MembershipPackagePromotion");

            migrationBuilder.DropTable(
                name: "MembershipPackageVersion");

            migrationBuilder.DropTable(
                name: "Membership");

            migrationBuilder.DropTable(
                name: "MembershipPackage");
        }
    }
}
