using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MembershipBenefitsAndAssociationKnowledge : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AssociationAiPolicy",
                columns: table => new
                {
                    scope_key = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    disclaimer = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    no_evidence_message = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssociationAiPolicy", x => x.scope_key);
                });

            migrationBuilder.CreateTable(
                name: "KnowledgeDocumentCategory",
                columns: table => new
                {
                    code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KnowledgeDocumentCategory", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "MembershipBenefitDefinition",
                columns: table => new
                {
                    code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    unit = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    measure_kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    reset_period = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    default_when_unset = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    enforced_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipBenefitDefinition", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "AssociationKnowledgeDocument",
                columns: table => new
                {
                    document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    category = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    original_file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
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
                    table.ForeignKey(
                        name: "FK_AssociationKnowledgeDocument_KnowledgeDocumentCategory_cate~",
                        column: x => x.category,
                        principalTable: "KnowledgeDocumentCategory",
                        principalColumn: "code",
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

            migrationBuilder.InsertData(
                table: "AssociationAiPolicy",
                columns: new[] { "scope_key", "disclaimer", "no_evidence_message", "tenant_id", "updated_at", "version" },
                values: new object[] { "PLATFORM", "Thông tin do trợ lý AI cung cấp chỉ để tham khảo. Vui lòng đối chiếu tài liệu chính thức và liên hệ hiệp hội khi cần xác nhận.", "Không tìm thấy thông tin phù hợp trong tài liệu của hiệp hội. Vui lòng liên hệ hiệp hội để được hướng dẫn.", null, new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 0L });

            migrationBuilder.InsertData(
                table: "KnowledgeDocumentCategory",
                columns: new[] { "code", "display_order", "name", "status", "version" },
                values: new object[,]
                {
                    { "CHARTER", 10, "Điều lệ", "ACTIVE", 0L },
                    { "GUIDE", 30, "Hướng dẫn", "ACTIVE", 0L },
                    { "REGULATION", 20, "Quy chế", "ACTIVE", 0L }
                });

            migrationBuilder.InsertData(
                table: "MembershipBenefitDefinition",
                columns: new[] { "code", "created_at", "default_when_unset", "description", "display_order", "enforced_by", "measure_kind", "name", "reset_period", "status", "unit", "updated_at", "version" },
                values: new object[,]
                {
                    { "AI_ASSISTANT_QUESTION", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "UNLIMITED", "Số câu hỏi gửi trợ lý AI trong tháng.", 40, "company-membership-service", "COUNTER", "Câu hỏi trợ lý AI", "MONTH", "ACTIVE", "câu hỏi", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 0L },
                    { "B2B_ACTIVE_BUSINESS_NEED", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "UNLIMITED", "Số nhu cầu đang hoạt động trong từng hiệp hội.", 20, "b2b-networking-service", "CONCURRENT", "Nhu cầu B2B đang hoạt động", "NONE", "ACTIVE", "nhu cầu", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 0L },
                    { "B2B_CONNECTION_REQUEST", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "UNLIMITED", "Số yêu cầu kết nối mới trong tháng.", 10, "b2b-networking-service", "COUNTER", "Yêu cầu kết nối B2B", "MONTH", "ACTIVE", "lượt", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 0L },
                    { "B2B_MEETING_REQUEST", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "UNLIMITED", "Số lịch hẹn mới trong tháng.", 30, "b2b-networking-service", "COUNTER", "Yêu cầu lịch hẹn B2B", "MONTH", "ACTIVE", "lượt", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 0L }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AssociationAiPolicy_tenant_id",
                table: "AssociationAiPolicy",
                column: "tenant_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssociationKnowledgeDocument_category",
                table: "AssociationKnowledgeDocument",
                column: "category");

            migrationBuilder.CreateIndex(
                name: "IX_AssociationKnowledgeDocument_tenant_id_status",
                table: "AssociationKnowledgeDocument",
                columns: new[] { "tenant_id", "status" });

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
                name: "IX_MembershipPackageVersionBenefit_benefit_code",
                table: "MembershipPackageVersionBenefit",
                column: "benefit_code");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AssociationAiPolicy");

            migrationBuilder.DropTable(
                name: "AssociationKnowledgeDocument");

            migrationBuilder.DropTable(
                name: "MembershipBenefitUsage");

            migrationBuilder.DropTable(
                name: "MembershipPackageVersionBenefit");

            migrationBuilder.DropTable(
                name: "KnowledgeDocumentCategory");

            migrationBuilder.DropTable(
                name: "MembershipBenefitDefinition");
        }
    }
}
