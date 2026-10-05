using System;
using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.IAM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialIamSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "account",
                columns: table => new
                {
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    display_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    email_verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    creation_source = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    created_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status_changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_account", x => x.account_id);
                    table.CheckConstraint("ck_account_creation_source", "creation_source IN ('SELF_REGISTRATION', 'INVITATION', 'BOOTSTRAP')");
                    table.CheckConstraint("ck_account_status", "status IN ('PENDING_VERIFICATION', 'ACTIVE', 'LOCKED', 'SUSPENDED', 'DEACTIVATED')");
                    table.ForeignKey(
                        name: "fk_account_created_by_account_id",
                        column: x => x.created_by_account_id,
                        principalTable: "account",
                        principalColumn: "account_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "inbox_message",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    producer_service = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    aggregate_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    aggregate_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payload_version = table.Column<int>(type: "integer", nullable: false),
                    payload = table.Column<JsonDocument>(type: "jsonb", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    retry_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    last_error = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_inbox_message", x => x.event_id);
                    table.CheckConstraint("ck_inbox_message_status", "status IN ('PENDING', 'PROCESSED', 'FAILED')");
                    table.CheckConstraint("ck_inbox_message_structure_1", "payload_version >= 1");
                    table.CheckConstraint("ck_inbox_message_structure_2", "retry_count >= 0");
                });

            migrationBuilder.CreateTable(
                name: "outbox_message",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    aggregate_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    aggregate_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payload_version = table.Column<int>(type: "integer", nullable: false),
                    payload = table.Column<JsonDocument>(type: "jsonb", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    retry_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    last_error = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_outbox_message", x => x.event_id);
                    table.CheckConstraint("ck_outbox_message_status", "status IN ('PENDING', 'PUBLISHED', 'FAILED')");
                    table.CheckConstraint("ck_outbox_message_structure_1", "payload_version >= 1");
                    table.CheckConstraint("ck_outbox_message_structure_2", "retry_count >= 0");
                });

            migrationBuilder.CreateTable(
                name: "permission",
                columns: table => new
                {
                    permission_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    service_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    is_custom_assignable = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_permission", x => x.permission_id);
                    table.CheckConstraint("ck_permission_status", "status IN ('ACTIVE', 'INACTIVE')");
                });

            migrationBuilder.CreateTable(
                name: "account_action_token",
                columns: table => new
                {
                    token_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    purpose = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    token_hash = table.Column<byte[]>(type: "bytea", nullable: false),
                    target_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    consumed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    invalidated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_account_action_token", x => x.token_id);
                    table.CheckConstraint("ck_account_action_token_purpose", "purpose IN ('EMAIL_VERIFICATION', 'PASSWORD_RESET', 'INITIAL_PASSWORD_SETUP', 'EMAIL_CHANGE_CONFIRMATION')");
                    table.ForeignKey(
                        name: "fk_account_action_token_account_id",
                        column: x => x.account_id,
                        principalTable: "account",
                        principalColumn: "account_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "account_security_state",
                columns: table => new
                {
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    failed_login_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    locked_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_successful_login_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_failed_login_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_mfa_failure_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    security_stamp = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_account_security_state", x => x.account_id);
                    table.CheckConstraint("ck_account_security_state_structure_1", "failed_login_count >= 0");
                    table.ForeignKey(
                        name: "fk_account_security_state_account_id",
                        column: x => x.account_id,
                        principalTable: "account",
                        principalColumn: "account_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "device",
                columns: table => new
                {
                    device_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    device_identifier_hash = table.Column<byte[]>(type: "bytea", nullable: false),
                    device_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    platform = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    browser = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    first_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_device", x => x.device_id);
                    table.ForeignKey(
                        name: "fk_device_account_id",
                        column: x => x.account_id,
                        principalTable: "account",
                        principalColumn: "account_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "mfa_factor",
                columns: table => new
                {
                    factor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    factor_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    secret_ciphertext = table.Column<byte[]>(type: "bytea", nullable: false),
                    encryption_key_version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mfa_factor", x => x.factor_id);
                    table.CheckConstraint("ck_mfa_factor_factor_type", "factor_type IN ('TOTP')");
                    table.CheckConstraint("ck_mfa_factor_status", "status IN ('PENDING', 'ACTIVE', 'REVOKED')");
                    table.ForeignKey(
                        name: "fk_mfa_factor_account_id",
                        column: x => x.account_id,
                        principalTable: "account",
                        principalColumn: "account_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "password_credential",
                columns: table => new
                {
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    password_hash = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    algorithm = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    password_changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    must_change_password = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    credential_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 1L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_password_credential", x => x.account_id);
                    table.CheckConstraint("ck_password_credential_structure_1", "credential_version >= 1");
                    table.ForeignKey(
                        name: "fk_password_credential_account_id",
                        column: x => x.account_id,
                        principalTable: "account",
                        principalColumn: "account_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "role",
                columns: table => new
                {
                    role_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    role_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    owner_scope_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    owner_scope_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_role", x => x.role_id);
                    table.CheckConstraint("ck_role_owner_scope_type", "owner_scope_type IN ('PLATFORM', 'TENANT', 'COMPANY')");
                    table.CheckConstraint("ck_role_role_type", "role_type IN ('SYSTEM', 'CUSTOM')");
                    table.CheckConstraint("ck_role_status", "status IN ('ACTIVE', 'INACTIVE')");
                    table.CheckConstraint("ck_role_structure_1", "(owner_scope_type = 'PLATFORM' AND owner_scope_id IS NULL) OR (owner_scope_type IN ('TENANT', 'COMPANY') AND owner_scope_id IS NOT NULL)");
                    table.ForeignKey(
                        name: "fk_role_created_by_account_id",
                        column: x => x.created_by_account_id,
                        principalTable: "account",
                        principalColumn: "account_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "permission_scope",
                columns: table => new
                {
                    permission_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scope_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_permission_scope", x => new { x.permission_id, x.scope_type });
                    table.CheckConstraint("ck_permission_scope_scope_type", "scope_type IN ('PLATFORM', 'TENANT', 'UNIT', 'COMPANY')");
                    table.ForeignKey(
                        name: "fk_permission_scope_permission_id",
                        column: x => x.permission_id,
                        principalTable: "permission",
                        principalColumn: "permission_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "session",
                columns: table => new
                {
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    device_id = table.Column<Guid>(type: "uuid", nullable: true),
                    ip_address = table.Column<IPAddress>(type: "inet", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    idle_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    absolute_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    mfa_verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    revoked_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    revoke_reason = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_session", x => x.session_id);
                    table.CheckConstraint("ck_session_structure_1", "idle_expires_at <= absolute_expires_at");
                    table.ForeignKey(
                        name: "fk_session_account_id",
                        column: x => x.account_id,
                        principalTable: "account",
                        principalColumn: "account_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_session_device_id",
                        column: x => x.device_id,
                        principalTable: "device",
                        principalColumn: "device_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_session_revoked_by_account_id",
                        column: x => x.revoked_by_account_id,
                        principalTable: "account",
                        principalColumn: "account_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "mfa_recovery_code",
                columns: table => new
                {
                    recovery_code_id = table.Column<Guid>(type: "uuid", nullable: false),
                    factor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code_hash = table.Column<byte[]>(type: "bytea", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mfa_recovery_code", x => x.recovery_code_id);
                    table.ForeignKey(
                        name: "fk_mfa_recovery_code_factor_id",
                        column: x => x.factor_id,
                        principalTable: "mfa_factor",
                        principalColumn: "factor_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "access_invitation",
                columns: table => new
                {
                    invitation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    inviter_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    invitee_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    role_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_scope_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    target_scope_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token_hash = table.Column<byte[]>(type: "bytea", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    accepted_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    accepted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_access_invitation", x => x.invitation_id);
                    table.CheckConstraint("ck_access_invitation_status", "status IN ('PENDING', 'ACCEPTED', 'CANCELLED', 'EXPIRED')");
                    table.CheckConstraint("ck_access_invitation_target_scope_type", "target_scope_type IN ('TENANT', 'UNIT', 'COMPANY')");
                    table.ForeignKey(
                        name: "fk_access_invitation_accepted_by_account_id",
                        column: x => x.accepted_by_account_id,
                        principalTable: "account",
                        principalColumn: "account_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_access_invitation_inviter_account_id",
                        column: x => x.inviter_account_id,
                        principalTable: "account",
                        principalColumn: "account_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_access_invitation_role_id",
                        column: x => x.role_id,
                        principalTable: "role",
                        principalColumn: "role_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "account_role_assignment",
                columns: table => new
                {
                    assignment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_scope_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    target_scope_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    grant_source_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    grant_source_id = table.Column<Guid>(type: "uuid", nullable: true),
                    effective_from = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    revoked_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    revoke_reason = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_account_role_assignment", x => x.assignment_id);
                    table.CheckConstraint("ck_account_role_assignment_grant_source_type", "grant_source_type IN ('BOOTSTRAP', 'INVITATION', 'MANUAL', 'DOMAIN_EVENT')");
                    table.CheckConstraint("ck_account_role_assignment_status", "status IN ('ACTIVE', 'REVOKED', 'EXPIRED')");
                    table.CheckConstraint("ck_account_role_assignment_structure_1", "(target_scope_type = 'PLATFORM' AND target_scope_id IS NULL) OR (target_scope_type IN ('TENANT', 'UNIT', 'COMPANY') AND target_scope_id IS NOT NULL)");
                    table.CheckConstraint("ck_account_role_assignment_target_scope_type", "target_scope_type IN ('PLATFORM', 'TENANT', 'UNIT', 'COMPANY')");
                    table.ForeignKey(
                        name: "fk_account_role_assignment_account_id",
                        column: x => x.account_id,
                        principalTable: "account",
                        principalColumn: "account_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_account_role_assignment_revoked_by_account_id",
                        column: x => x.revoked_by_account_id,
                        principalTable: "account",
                        principalColumn: "account_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_account_role_assignment_role_id",
                        column: x => x.role_id,
                        principalTable: "role",
                        principalColumn: "role_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "role_permission",
                columns: table => new
                {
                    role_id = table.Column<Guid>(type: "uuid", nullable: false),
                    permission_id = table.Column<Guid>(type: "uuid", nullable: false),
                    granted_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    granted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_role_permission", x => new { x.role_id, x.permission_id });
                    table.ForeignKey(
                        name: "fk_role_permission_granted_by_account_id",
                        column: x => x.granted_by_account_id,
                        principalTable: "account",
                        principalColumn: "account_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_role_permission_permission_id",
                        column: x => x.permission_id,
                        principalTable: "permission",
                        principalColumn: "permission_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_role_permission_role_id",
                        column: x => x.role_id,
                        principalTable: "role",
                        principalColumn: "role_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "refresh_token",
                columns: table => new
                {
                    refresh_token_id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    parent_token_id = table.Column<Guid>(type: "uuid", nullable: true),
                    token_hash = table.Column<byte[]>(type: "bytea", nullable: false),
                    issued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    consumed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    reuse_detected_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_refresh_token", x => x.refresh_token_id);
                    table.CheckConstraint("ck_refresh_token_structure_1", "expires_at > issued_at");
                    table.ForeignKey(
                        name: "fk_refresh_token_parent_token_id",
                        column: x => x.parent_token_id,
                        principalTable: "refresh_token",
                        principalColumn: "refresh_token_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_refresh_token_session_id",
                        column: x => x.session_id,
                        principalTable: "session",
                        principalColumn: "session_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_access_invitation_accepted_by_account_id",
                table: "access_invitation",
                column: "accepted_by_account_id");

            migrationBuilder.CreateIndex(
                name: "ix_access_invitation_invitee_email",
                table: "access_invitation",
                column: "invitee_email");

            migrationBuilder.CreateIndex(
                name: "ix_access_invitation_inviter_account_id",
                table: "access_invitation",
                column: "inviter_account_id");

            migrationBuilder.CreateIndex(
                name: "ix_access_invitation_role_id",
                table: "access_invitation",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "ix_access_invitation_status_expires_at",
                table: "access_invitation",
                columns: new[] { "status", "expires_at" });

            migrationBuilder.CreateIndex(
                name: "ix_access_invitation_target_scope_type_target_scope_id",
                table: "access_invitation",
                columns: new[] { "target_scope_type", "target_scope_id" });

            migrationBuilder.CreateIndex(
                name: "ux_access_invitation_token_hash",
                table: "access_invitation",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_account_created_by_account_id",
                table: "account",
                column: "created_by_account_id");

            migrationBuilder.CreateIndex(
                name: "ix_account_status",
                table: "account",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ix_account_action_token_account_id_purpose",
                table: "account_action_token",
                columns: new[] { "account_id", "purpose" });

            migrationBuilder.CreateIndex(
                name: "ux_account_action_token_token_hash",
                table: "account_action_token",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_account_role_assignment_account_id",
                table: "account_role_assignment",
                column: "account_id");

            migrationBuilder.CreateIndex(
                name: "ix_account_role_assignment_revoked_by_account_id",
                table: "account_role_assignment",
                column: "revoked_by_account_id");

            migrationBuilder.CreateIndex(
                name: "ix_account_role_assignment_role_id",
                table: "account_role_assignment",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "ix_account_role_assignment_target_scope_type_target_scope_id",
                table: "account_role_assignment",
                columns: new[] { "target_scope_type", "target_scope_id" });

            migrationBuilder.CreateIndex(
                name: "ux_account_role_assignment_active",
                table: "account_role_assignment",
                columns: new[] { "account_id", "role_id", "target_scope_type", "target_scope_id" },
                unique: true,
                filter: "status = 'ACTIVE'")
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ux_device_account_id_device_identifier_hash",
                table: "device",
                columns: new[] { "account_id", "device_identifier_hash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_inbox_message_status_received_at",
                table: "inbox_message",
                columns: new[] { "status", "received_at" });

            migrationBuilder.CreateIndex(
                name: "ix_mfa_factor_account_id_status",
                table: "mfa_factor",
                columns: new[] { "account_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_mfa_recovery_code_factor_id_used_at",
                table: "mfa_recovery_code",
                columns: new[] { "factor_id", "used_at" });

            migrationBuilder.CreateIndex(
                name: "ux_mfa_recovery_code_code_hash",
                table: "mfa_recovery_code",
                column: "code_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_outbox_message_status_occurred_at",
                table: "outbox_message",
                columns: new[] { "status", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "ux_permission_code",
                table: "permission",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_refresh_token_parent_token_id",
                table: "refresh_token",
                column: "parent_token_id");

            migrationBuilder.CreateIndex(
                name: "ix_refresh_token_session_id",
                table: "refresh_token",
                column: "session_id");

            migrationBuilder.CreateIndex(
                name: "ux_refresh_token_token_hash",
                table: "refresh_token",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_role_created_by_account_id",
                table: "role",
                column: "created_by_account_id");

            migrationBuilder.CreateIndex(
                name: "ux_role_code_owner_scope_type_owner_scope_id",
                table: "role",
                columns: new[] { "code", "owner_scope_type", "owner_scope_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_role_permission_granted_by_account_id",
                table: "role_permission",
                column: "granted_by_account_id");

            migrationBuilder.CreateIndex(
                name: "ix_role_permission_permission_id",
                table: "role_permission",
                column: "permission_id");

            migrationBuilder.CreateIndex(
                name: "ix_session_account_id_revoked_at",
                table: "session",
                columns: new[] { "account_id", "revoked_at" });

            migrationBuilder.CreateIndex(
                name: "ix_session_device_id",
                table: "session",
                column: "device_id");

            migrationBuilder.CreateIndex(
                name: "ix_session_revoked_by_account_id",
                table: "session",
                column: "revoked_by_account_id");

            // Unqualified names intentionally honor Search Path for isolated test schemas.
            migrationBuilder.Sql("CREATE UNIQUE INDEX ux_account_email_lower ON account (lower(email));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX ux_account_email_lower;");

            migrationBuilder.DropTable(
                name: "access_invitation");

            migrationBuilder.DropTable(
                name: "account_action_token");

            migrationBuilder.DropTable(
                name: "account_role_assignment");

            migrationBuilder.DropTable(
                name: "account_security_state");

            migrationBuilder.DropTable(
                name: "inbox_message");

            migrationBuilder.DropTable(
                name: "mfa_recovery_code");

            migrationBuilder.DropTable(
                name: "outbox_message");

            migrationBuilder.DropTable(
                name: "password_credential");

            migrationBuilder.DropTable(
                name: "permission_scope");

            migrationBuilder.DropTable(
                name: "refresh_token");

            migrationBuilder.DropTable(
                name: "role_permission");

            migrationBuilder.DropTable(
                name: "mfa_factor");

            migrationBuilder.DropTable(
                name: "session");

            migrationBuilder.DropTable(
                name: "permission");

            migrationBuilder.DropTable(
                name: "role");

            migrationBuilder.DropTable(
                name: "device");

            migrationBuilder.DropTable(
                name: "account");
        }
    }
}
