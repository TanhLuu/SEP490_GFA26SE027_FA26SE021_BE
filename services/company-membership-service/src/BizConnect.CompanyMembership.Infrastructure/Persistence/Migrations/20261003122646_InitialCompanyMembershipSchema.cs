using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCompanyMembershipSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Company",
                columns: table => new
                {
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tax_id = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false),
                    legal_name = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    display_name = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    founded_date = table.Column<DateOnly>(type: "date", nullable: true),
                    website_url = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    description = table.Column<string>(type: "text", nullable: true),
                    logo_object_key = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    company_size = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    verified_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Company", x => x.company_id);
                    table.CheckConstraint("CK_Company_status", "\"status\" IN ('PENDING_VERIFICATION', 'ACTIVE', 'SUSPENDED', 'DEACTIVATED')");
                });

            migrationBuilder.CreateTable(
                name: "InboxMessage",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    producer_service = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    aggregate_type = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    aggregate_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payload_version = table.Column<int>(type: "integer", nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    received_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    processed_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    retry_count = table.Column<int>(type: "integer", nullable: false),
                    last_error = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InboxMessage", x => x.event_id);
                    table.CheckConstraint("CK_InboxMessage_status", "\"status\" IN ('PENDING', 'PROCESSED', 'FAILED')");
                });

            migrationBuilder.CreateTable(
                name: "Industry",
                columns: table => new
                {
                    industry_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false),
                    name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    parent_industry_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Industry", x => x.industry_id);
                    table.CheckConstraint("CK_Industry_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
                    table.ForeignKey(
                        name: "FK_Industry_Industry_parent_industry_id",
                        column: x => x.parent_industry_id,
                        principalTable: "Industry",
                        principalColumn: "industry_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MembershipRequirement",
                columns: table => new
                {
                    membership_requirement_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false),
                    name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    requirement_type = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    is_required = table.Column<bool>(type: "boolean", nullable: false),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipRequirement", x => x.membership_requirement_id);
                    table.CheckConstraint("CK_MembershipRequirement_requirement_type", "\"requirement_type\" IN ('INFORMATION', 'DOCUMENT')");
                    table.CheckConstraint("CK_MembershipRequirement_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
                });

            migrationBuilder.CreateTable(
                name: "MembershipTag",
                columns: table => new
                {
                    membership_tag_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipTag", x => x.membership_tag_id);
                    table.CheckConstraint("CK_MembershipTag_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
                });

            migrationBuilder.CreateTable(
                name: "MembershipTier",
                columns: table => new
                {
                    tier_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false),
                    name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipTier", x => x.tier_id);
                    table.CheckConstraint("CK_MembershipTier_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
                });

            migrationBuilder.CreateTable(
                name: "OrganizationUnitType",
                columns: table => new
                {
                    unit_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false),
                    name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationUnitType", x => x.unit_type_id);
                    table.CheckConstraint("CK_OrganizationUnitType_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
                });

            migrationBuilder.CreateTable(
                name: "OutboxMessage",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    aggregate_type = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    aggregate_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payload_version = table.Column<int>(type: "integer", nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    published_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    retry_count = table.Column<int>(type: "integer", nullable: false),
                    last_error = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxMessage", x => x.event_id);
                    table.CheckConstraint("CK_OutboxMessage_status", "\"status\" IN ('PENDING', 'PUBLISHED', 'FAILED')");
                });

            migrationBuilder.CreateTable(
                name: "BusinessRegistration",
                columns: table => new
                {
                    registration_id = table.Column<Guid>(type: "uuid", nullable: false),
                    applicant_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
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
                    table.PrimaryKey("PK_BusinessRegistration", x => x.registration_id);
                    table.CheckConstraint("CK_BusinessRegistration_status", "\"status\" IN ('DRAFT', 'SUBMITTED', 'UNDER_REVIEW', 'NEED_MORE_INFO', 'APPROVED', 'REJECTED')");
                    table.ForeignKey(
                        name: "FK_BusinessRegistration_Company_company_id",
                        column: x => x.company_id,
                        principalTable: "Company",
                        principalColumn: "company_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompanyCapability",
                columns: table => new
                {
                    capability_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "text", nullable: false),
                    visibility_level = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyCapability", x => x.capability_id);
                    table.CheckConstraint("CK_CompanyCapability_status", "\"status\" IN ('ACTIVE', 'ARCHIVED')");
                    table.CheckConstraint("CK_CompanyCapability_visibility_level", "\"visibility_level\" IN ('PUBLIC', 'ASSOCIATION_MEMBERS', 'CONNECTED_ONLY', 'PRIVATE')");
                    table.ForeignKey(
                        name: "FK_CompanyCapability_Company_company_id",
                        column: x => x.company_id,
                        principalTable: "Company",
                        principalColumn: "company_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompanyContact",
                columns: table => new
                {
                    company_contact_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    contact_type = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    label = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    value = table.Column<string>(type: "text", nullable: false),
                    is_primary = table.Column<bool>(type: "boolean", nullable: false),
                    visibility_level = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyContact", x => x.company_contact_id);
                    table.CheckConstraint("CK_CompanyContact_contact_type", "\"contact_type\" IN ('EMAIL', 'PHONE', 'ADDRESS', 'WEBSITE', 'OTHER')");
                    table.CheckConstraint("CK_CompanyContact_visibility_level", "\"visibility_level\" IN ('PUBLIC', 'ASSOCIATION_MEMBERS', 'CONNECTED_ONLY', 'PRIVATE')");
                    table.ForeignKey(
                        name: "FK_CompanyContact_Company_company_id",
                        column: x => x.company_id,
                        principalTable: "Company",
                        principalColumn: "company_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompanyMarket",
                columns: table => new
                {
                    company_market_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    market_type = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    market_code = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false),
                    market_name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    is_primary = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyMarket", x => x.company_market_id);
                    table.CheckConstraint("CK_CompanyMarket_market_type", "\"market_type\" IN ('DOMESTIC_REGION', 'COUNTRY', 'EXPORT_MARKET')");
                    table.ForeignKey(
                        name: "FK_CompanyMarket_Company_company_id",
                        column: x => x.company_id,
                        principalTable: "Company",
                        principalColumn: "company_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompanyRepresentative",
                columns: table => new
                {
                    representative_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    full_name_snapshot = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    position_title = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true),
                    is_primary = table.Column<bool>(type: "boolean", nullable: false),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyRepresentative", x => x.representative_id);
                    table.CheckConstraint("CK_CompanyRepresentative_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
                    table.ForeignKey(
                        name: "FK_CompanyRepresentative_Company_company_id",
                        column: x => x.company_id,
                        principalTable: "Company",
                        principalColumn: "company_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompanyVisibilityPolicy",
                columns: table => new
                {
                    visibility_policy_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    resource_type = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    visibility_level = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyVisibilityPolicy", x => x.visibility_policy_id);
                    table.CheckConstraint("CK_CompanyVisibilityPolicy_resource_type", "\"resource_type\" IN ('PROFILE', 'CONTACT', 'PRODUCT_SERVICE', 'CAPABILITY')");
                    table.CheckConstraint("CK_CompanyVisibilityPolicy_visibility_level", "\"visibility_level\" IN ('PUBLIC', 'ASSOCIATION_MEMBERS', 'CONNECTED_ONLY', 'PRIVATE')");
                    table.ForeignKey(
                        name: "FK_CompanyVisibilityPolicy_Company_company_id",
                        column: x => x.company_id,
                        principalTable: "Company",
                        principalColumn: "company_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProductService",
                columns: table => new
                {
                    product_service_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    category_text = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true),
                    visibility_level = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductService", x => x.product_service_id);
                    table.CheckConstraint("CK_ProductService_status", "\"status\" IN ('ACTIVE', 'ARCHIVED')");
                    table.CheckConstraint("CK_ProductService_visibility_level", "\"visibility_level\" IN ('PUBLIC', 'ASSOCIATION_MEMBERS', 'CONNECTED_ONLY', 'PRIVATE')");
                    table.ForeignKey(
                        name: "FK_ProductService_Company_company_id",
                        column: x => x.company_id,
                        principalTable: "Company",
                        principalColumn: "company_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompanyIndustry",
                columns: table => new
                {
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    industry_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_primary = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyIndustry", x => new { x.company_id, x.industry_id });
                    table.ForeignKey(
                        name: "FK_CompanyIndustry_Company_company_id",
                        column: x => x.company_id,
                        principalTable: "Company",
                        principalColumn: "company_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompanyIndustry_Industry_industry_id",
                        column: x => x.industry_id,
                        principalTable: "Industry",
                        principalColumn: "industry_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Membership",
                columns: table => new
                {
                    membership_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tier_id = table.Column<Guid>(type: "uuid", nullable: false),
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
                        principalTable: "Company",
                        principalColumn: "company_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Membership_MembershipTier_tier_id",
                        column: x => x.tier_id,
                        principalTable: "MembershipTier",
                        principalColumn: "tier_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MembershipApplication",
                columns: table => new
                {
                    application_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_tier_id = table.Column<Guid>(type: "uuid", nullable: true),
                    approved_tier_id = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.CheckConstraint("CK_MembershipApplication_status", "\"status\" IN ('DRAFT', 'SUBMITTED', 'NEED_MORE_INFO', 'APPROVED', 'REJECTED', 'WITHDRAWN')");
                    table.ForeignKey(
                        name: "FK_MembershipApplication_Company_company_id",
                        column: x => x.company_id,
                        principalTable: "Company",
                        principalColumn: "company_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MembershipApplication_MembershipTier_approved_tier_id",
                        column: x => x.approved_tier_id,
                        principalTable: "MembershipTier",
                        principalColumn: "tier_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MembershipApplication_MembershipTier_requested_tier_id",
                        column: x => x.requested_tier_id,
                        principalTable: "MembershipTier",
                        principalColumn: "tier_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MembershipInvitation",
                columns: table => new
                {
                    invitation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    proposed_tier_id = table.Column<Guid>(type: "uuid", nullable: true),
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
                        principalTable: "Company",
                        principalColumn: "company_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MembershipInvitation_MembershipTier_proposed_tier_id",
                        column: x => x.proposed_tier_id,
                        principalTable: "MembershipTier",
                        principalColumn: "tier_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MembershipTierBenefit",
                columns: table => new
                {
                    tier_benefit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tier_id = table.Column<Guid>(type: "uuid", nullable: false),
                    benefit_name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false, defaultValue: 0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipTierBenefit", x => x.tier_benefit_id);
                    table.ForeignKey(
                        name: "FK_MembershipTierBenefit_MembershipTier_tier_id",
                        column: x => x.tier_id,
                        principalTable: "MembershipTier",
                        principalColumn: "tier_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrganizationUnit",
                columns: table => new
                {
                    organization_unit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    parent_unit_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationUnit", x => x.organization_unit_id);
                    table.CheckConstraint("CK_OrganizationUnit_status", "\"status\" IN ('ACTIVE', 'INACTIVE', 'ARCHIVED')");
                    table.ForeignKey(
                        name: "FK_OrganizationUnit_OrganizationUnitType_unit_type_id",
                        column: x => x.unit_type_id,
                        principalTable: "OrganizationUnitType",
                        principalColumn: "unit_type_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrganizationUnit_OrganizationUnit_parent_unit_id",
                        column: x => x.parent_unit_id,
                        principalTable: "OrganizationUnit",
                        principalColumn: "organization_unit_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BusinessRegistrationDocument",
                columns: table => new
                {
                    document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    registration_id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_type = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false),
                    file_name = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    object_key = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false),
                    content_type = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false),
                    checksum_sha256 = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    uploaded_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessRegistrationDocument", x => x.document_id);
                    table.ForeignKey(
                        name: "FK_BusinessRegistrationDocument_BusinessRegistration_registrat~",
                        column: x => x.registration_id,
                        principalTable: "BusinessRegistration",
                        principalColumn: "registration_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BusinessRegistrationHistory",
                columns: table => new
                {
                    history_id = table.Column<Guid>(type: "uuid", nullable: false),
                    registration_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true),
                    to_status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    reason = table.Column<string>(type: "text", nullable: true),
                    changed_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    changed_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessRegistrationHistory", x => x.history_id);
                    table.CheckConstraint("CK_BusinessRegistrationHistory_from_status", "\"from_status\" IN ('DRAFT', 'SUBMITTED', 'UNDER_REVIEW', 'NEED_MORE_INFO', 'APPROVED', 'REJECTED')");
                    table.CheckConstraint("CK_BusinessRegistrationHistory_to_status", "\"to_status\" IN ('DRAFT', 'SUBMITTED', 'UNDER_REVIEW', 'NEED_MORE_INFO', 'APPROVED', 'REJECTED')");
                    table.ForeignKey(
                        name: "FK_BusinessRegistrationHistory_BusinessRegistration_registrati~",
                        column: x => x.registration_id,
                        principalTable: "BusinessRegistration",
                        principalColumn: "registration_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MemberOffer",
                columns: table => new
                {
                    member_offer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    membership_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "text", nullable: false),
                    valid_from = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    valid_to = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    created_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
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

            migrationBuilder.CreateTable(
                name: "MembershipChangeRequest",
                columns: table => new
                {
                    change_request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    membership_id = table.Column<Guid>(type: "uuid", nullable: false),
                    request_type = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    requested_tier_id = table.Column<Guid>(type: "uuid", nullable: true),
                    requested_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    reviewed_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reviewed_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipChangeRequest", x => x.change_request_id);
                    table.CheckConstraint("CK_MembershipChangeRequest_request_type", "\"request_type\" IN ('UPGRADE_TIER', 'DOWNGRADE_TIER', 'LEAVE_ASSOCIATION', 'REACTIVATE')");
                    table.CheckConstraint("CK_MembershipChangeRequest_status", "\"status\" IN ('PENDING', 'APPROVED', 'REJECTED', 'CANCELLED')");
                    table.ForeignKey(
                        name: "FK_MembershipChangeRequest_MembershipTier_requested_tier_id",
                        column: x => x.requested_tier_id,
                        principalTable: "MembershipTier",
                        principalColumn: "tier_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MembershipChangeRequest_Membership_membership_id",
                        column: x => x.membership_id,
                        principalTable: "Membership",
                        principalColumn: "membership_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MembershipContact",
                columns: table => new
                {
                    membership_contact_id = table.Column<Guid>(type: "uuid", nullable: false),
                    membership_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    full_name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    position_title = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true),
                    email = table.Column<string>(type: "varchar(320)", maxLength: 320, nullable: true),
                    phone = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true),
                    is_primary = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipContact", x => x.membership_contact_id);
                    table.ForeignKey(
                        name: "FK_MembershipContact_Membership_membership_id",
                        column: x => x.membership_id,
                        principalTable: "Membership",
                        principalColumn: "membership_id",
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
                    from_tier_id = table.Column<Guid>(type: "uuid", nullable: true),
                    to_tier_id = table.Column<Guid>(type: "uuid", nullable: true),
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
                        name: "FK_MembershipHistory_MembershipTier_from_tier_id",
                        column: x => x.from_tier_id,
                        principalTable: "MembershipTier",
                        principalColumn: "tier_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MembershipHistory_MembershipTier_to_tier_id",
                        column: x => x.to_tier_id,
                        principalTable: "MembershipTier",
                        principalColumn: "tier_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MembershipHistory_Membership_membership_id",
                        column: x => x.membership_id,
                        principalTable: "Membership",
                        principalColumn: "membership_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MembershipTagAssignment",
                columns: table => new
                {
                    membership_id = table.Column<Guid>(type: "uuid", nullable: false),
                    membership_tag_id = table.Column<Guid>(type: "uuid", nullable: false),
                    assigned_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    assigned_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipTagAssignment", x => new { x.membership_id, x.membership_tag_id });
                    table.ForeignKey(
                        name: "FK_MembershipTagAssignment_MembershipTag_membership_tag_id",
                        column: x => x.membership_tag_id,
                        principalTable: "MembershipTag",
                        principalColumn: "membership_tag_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MembershipTagAssignment_Membership_membership_id",
                        column: x => x.membership_id,
                        principalTable: "Membership",
                        principalColumn: "membership_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MembershipApplicationRequirement",
                columns: table => new
                {
                    application_requirement_id = table.Column<Guid>(type: "uuid", nullable: false),
                    application_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requirement_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requirement_code_snapshot = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false),
                    requirement_name_snapshot = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    requirement_type_snapshot = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    is_required_snapshot = table.Column<bool>(type: "boolean", nullable: false),
                    response_text = table.Column<string>(type: "text", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipApplicationRequirement", x => x.application_requirement_id);
                    table.CheckConstraint("CK_MembershipApplicationRequirement_requirement_type_snapshot", "\"requirement_type_snapshot\" IN ('INFORMATION', 'DOCUMENT')");
                    table.ForeignKey(
                        name: "FK_MembershipApplicationRequirement_MembershipApplication_appl~",
                        column: x => x.application_id,
                        principalTable: "MembershipApplication",
                        principalColumn: "application_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MembershipApplicationRequirement_MembershipRequirement_requ~",
                        column: x => x.requirement_id,
                        principalTable: "MembershipRequirement",
                        principalColumn: "membership_requirement_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MembershipInformationRequest",
                columns: table => new
                {
                    information_request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    application_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    message = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    requested_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    responded_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    response_message = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipInformationRequest", x => x.information_request_id);
                    table.CheckConstraint("CK_MembershipInformationRequest_status", "\"status\" IN ('OPEN', 'RESPONDED', 'CLOSED')");
                    table.ForeignKey(
                        name: "FK_MembershipInformationRequest_MembershipApplication_applicat~",
                        column: x => x.application_id,
                        principalTable: "MembershipApplication",
                        principalColumn: "application_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrganizationUnitMembership",
                columns: table => new
                {
                    organization_unit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    membership_id = table.Column<Guid>(type: "uuid", nullable: false),
                    joined_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    left_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationUnitMembership", x => new { x.organization_unit_id, x.membership_id });
                    table.CheckConstraint("CK_OrganizationUnitMembership_status", "\"status\" IN ('ACTIVE', 'LEFT')");
                    table.ForeignKey(
                        name: "FK_OrganizationUnitMembership_Membership_membership_id",
                        column: x => x.membership_id,
                        principalTable: "Membership",
                        principalColumn: "membership_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrganizationUnitMembership_OrganizationUnit_organization_un~",
                        column: x => x.organization_unit_id,
                        principalTable: "OrganizationUnit",
                        principalColumn: "organization_unit_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MembershipApplicationDocument",
                columns: table => new
                {
                    document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    application_id = table.Column<Guid>(type: "uuid", nullable: false),
                    application_requirement_id = table.Column<Guid>(type: "uuid", nullable: true),
                    document_type = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false),
                    file_name = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    object_key = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false),
                    checksum_sha256 = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    uploaded_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipApplicationDocument", x => x.document_id);
                    table.ForeignKey(
                        name: "FK_MembershipApplicationDocument_MembershipApplicationRequirem~",
                        column: x => x.application_requirement_id,
                        principalTable: "MembershipApplicationRequirement",
                        principalColumn: "application_requirement_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MembershipApplicationDocument_MembershipApplication_applica~",
                        column: x => x.application_id,
                        principalTable: "MembershipApplication",
                        principalColumn: "application_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BusinessRegistration_company_id",
                table: "BusinessRegistration",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessRegistrationDocument_registration_id",
                table: "BusinessRegistrationDocument",
                column: "registration_id");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessRegistrationHistory_registration_id_changed_at",
                table: "BusinessRegistrationHistory",
                columns: new[] { "registration_id", "changed_at" });

            migrationBuilder.CreateIndex(
                name: "IX_Company_tax_id",
                table: "Company",
                column: "tax_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CompanyCapability_company_id",
                table: "CompanyCapability",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "IX_CompanyContact_company_id_contact_type",
                table: "CompanyContact",
                columns: new[] { "company_id", "contact_type" });

            migrationBuilder.CreateIndex(
                name: "IX_CompanyIndustry_industry_id",
                table: "CompanyIndustry",
                column: "industry_id");

            migrationBuilder.CreateIndex(
                name: "IX_CompanyMarket_company_id_market_type_market_code",
                table: "CompanyMarket",
                columns: new[] { "company_id", "market_type", "market_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CompanyRepresentative_company_id_account_id",
                table: "CompanyRepresentative",
                columns: new[] { "company_id", "account_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CompanyVisibilityPolicy_company_id_resource_type",
                table: "CompanyVisibilityPolicy",
                columns: new[] { "company_id", "resource_type" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InboxMessage_status_received_at",
                table: "InboxMessage",
                columns: new[] { "status", "received_at" });

            migrationBuilder.CreateIndex(
                name: "IX_Industry_code",
                table: "Industry",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Industry_parent_industry_id",
                table: "Industry",
                column: "parent_industry_id");

            migrationBuilder.CreateIndex(
                name: "IX_MemberOffer_membership_id_status_valid_to",
                table: "MemberOffer",
                columns: new[] { "membership_id", "status", "valid_to" });

            migrationBuilder.CreateIndex(
                name: "IX_Membership_company_id",
                table: "Membership",
                column: "company_id");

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
                name: "IX_Membership_tier_id",
                table: "Membership",
                column: "tier_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipApplication_approved_tier_id",
                table: "MembershipApplication",
                column: "approved_tier_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipApplication_company_id",
                table: "MembershipApplication",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipApplication_requested_tier_id",
                table: "MembershipApplication",
                column: "requested_tier_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipApplicationDocument_application_id",
                table: "MembershipApplicationDocument",
                column: "application_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipApplicationDocument_application_requirement_id",
                table: "MembershipApplicationDocument",
                column: "application_requirement_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipApplicationRequirement_application_id_requirement~",
                table: "MembershipApplicationRequirement",
                columns: new[] { "application_id", "requirement_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MembershipApplicationRequirement_requirement_id",
                table: "MembershipApplicationRequirement",
                column: "requirement_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipChangeRequest_membership_id",
                table: "MembershipChangeRequest",
                column: "membership_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipChangeRequest_requested_tier_id",
                table: "MembershipChangeRequest",
                column: "requested_tier_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipContact_membership_id",
                table: "MembershipContact",
                column: "membership_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipHistory_from_tier_id",
                table: "MembershipHistory",
                column: "from_tier_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipHistory_membership_id_occurred_at",
                table: "MembershipHistory",
                columns: new[] { "membership_id", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "IX_MembershipHistory_to_tier_id",
                table: "MembershipHistory",
                column: "to_tier_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipInformationRequest_application_id",
                table: "MembershipInformationRequest",
                column: "application_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipInvitation_company_id",
                table: "MembershipInvitation",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipInvitation_proposed_tier_id",
                table: "MembershipInvitation",
                column: "proposed_tier_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipInvitation_tenant_id_company_id_status",
                table: "MembershipInvitation",
                columns: new[] { "tenant_id", "company_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_MembershipRequirement_tenant_id_code",
                table: "MembershipRequirement",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MembershipTag_tenant_id_name",
                table: "MembershipTag",
                columns: new[] { "tenant_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MembershipTagAssignment_membership_tag_id",
                table: "MembershipTagAssignment",
                column: "membership_tag_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipTier_tenant_id_code",
                table: "MembershipTier",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MembershipTierBenefit_tier_id",
                table: "MembershipTierBenefit",
                column: "tier_id");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationUnit_parent_unit_id",
                table: "OrganizationUnit",
                column: "parent_unit_id");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationUnit_unit_type_id",
                table: "OrganizationUnit",
                column: "unit_type_id");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationUnitMembership_membership_id",
                table: "OrganizationUnitMembership",
                column: "membership_id");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationUnitType_tenant_id_code",
                table: "OrganizationUnitType",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessage_status_occurred_at",
                table: "OutboxMessage",
                columns: new[] { "status", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductService_company_id",
                table: "ProductService",
                column: "company_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BusinessRegistrationDocument");

            migrationBuilder.DropTable(
                name: "BusinessRegistrationHistory");

            migrationBuilder.DropTable(
                name: "CompanyCapability");

            migrationBuilder.DropTable(
                name: "CompanyContact");

            migrationBuilder.DropTable(
                name: "CompanyIndustry");

            migrationBuilder.DropTable(
                name: "CompanyMarket");

            migrationBuilder.DropTable(
                name: "CompanyRepresentative");

            migrationBuilder.DropTable(
                name: "CompanyVisibilityPolicy");

            migrationBuilder.DropTable(
                name: "InboxMessage");

            migrationBuilder.DropTable(
                name: "MemberOffer");

            migrationBuilder.DropTable(
                name: "MembershipApplicationDocument");

            migrationBuilder.DropTable(
                name: "MembershipChangeRequest");

            migrationBuilder.DropTable(
                name: "MembershipContact");

            migrationBuilder.DropTable(
                name: "MembershipHistory");

            migrationBuilder.DropTable(
                name: "MembershipInformationRequest");

            migrationBuilder.DropTable(
                name: "MembershipInvitation");

            migrationBuilder.DropTable(
                name: "MembershipTagAssignment");

            migrationBuilder.DropTable(
                name: "MembershipTierBenefit");

            migrationBuilder.DropTable(
                name: "OrganizationUnitMembership");

            migrationBuilder.DropTable(
                name: "OutboxMessage");

            migrationBuilder.DropTable(
                name: "ProductService");

            migrationBuilder.DropTable(
                name: "BusinessRegistration");

            migrationBuilder.DropTable(
                name: "Industry");

            migrationBuilder.DropTable(
                name: "MembershipApplicationRequirement");

            migrationBuilder.DropTable(
                name: "MembershipTag");

            migrationBuilder.DropTable(
                name: "Membership");

            migrationBuilder.DropTable(
                name: "OrganizationUnit");

            migrationBuilder.DropTable(
                name: "MembershipApplication");

            migrationBuilder.DropTable(
                name: "MembershipRequirement");

            migrationBuilder.DropTable(
                name: "OrganizationUnitType");

            migrationBuilder.DropTable(
                name: "Company");

            migrationBuilder.DropTable(
                name: "MembershipTier");
        }
    }
}
