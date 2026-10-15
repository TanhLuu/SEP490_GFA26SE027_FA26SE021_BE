using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialBillingPaymentSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChargeRule",
                columns: table => new
                {
                    charge_rule_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    charge_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    source_ref_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    currency = table.Column<string>(type: "character(3)", maxLength: 3, nullable: false),
                    billing_cycle = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    effective_from = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    effective_to = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChargeRule", x => x.charge_rule_id);
                    table.CheckConstraint("CK_ChargeRule_amount", "\"amount\" > 0");
                    table.CheckConstraint("CK_ChargeRule_billing_cycle", "\"billing_cycle\" IN ('ONE_TIME', 'MONTHLY', 'YEARLY', 'TERM')");
                    table.CheckConstraint("CK_ChargeRule_charge_type", "\"charge_type\" IN ('MEMBERSHIP_FEE', 'EVENT_FEE')");
                    table.CheckConstraint("CK_ChargeRule_effective_period", "\"effective_to\" IS NULL OR \"effective_to\" > \"effective_from\"");
                    table.CheckConstraint("CK_ChargeRule_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
                });

            migrationBuilder.CreateTable(
                name: "InboxMessage",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    producer_service = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    aggregate_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    aggregate_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payload_version = table.Column<int>(type: "integer", nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    retry_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    last_error = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InboxMessage", x => x.event_id);
                    table.CheckConstraint("CK_InboxMessage_status", "\"status\" IN ('PENDING', 'PROCESSED', 'FAILED')");
                });

            migrationBuilder.CreateTable(
                name: "Invoice",
                columns: table => new
                {
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payer_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    payer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payee_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    payee_id = table.Column<Guid>(type: "uuid", nullable: true),
                    source_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    source_id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_number = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    currency = table.Column<string>(type: "character(3)", maxLength: 3, nullable: false),
                    subtotal = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    total_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    paid_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false, defaultValue: 0m),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    issued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    due_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    paid_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Invoice", x => x.invoice_id);
                    table.CheckConstraint("CK_Invoice_amounts", "\"subtotal\" >= 0 AND \"total_amount\" >= 0 AND \"paid_amount\" >= 0");
                    table.CheckConstraint("CK_Invoice_charge_parties", "(\"source_type\" = 'PLATFORM_SUBSCRIPTION' AND \"payer_type\" = 'TENANT' AND \"payee_type\" = 'PLATFORM' AND \"payee_id\" IS NULL) OR (\"source_type\" IN ('MEMBERSHIP_FEE','EVENT_FEE') AND \"payer_type\" = 'COMPANY' AND \"payee_type\" = 'TENANT' AND \"payee_id\" IS NOT NULL)");
                    table.CheckConstraint("CK_Invoice_payee_type", "\"payee_type\" IN ('PLATFORM', 'TENANT')");
                    table.CheckConstraint("CK_Invoice_payer_type", "\"payer_type\" IN ('TENANT', 'COMPANY')");
                    table.CheckConstraint("CK_Invoice_source_type", "\"source_type\" IN ('PLATFORM_SUBSCRIPTION', 'MEMBERSHIP_FEE', 'EVENT_FEE')");
                    table.CheckConstraint("CK_Invoice_status", "\"status\" IN ('DRAFT', 'ISSUED', 'PARTIALLY_PAID', 'PAID', 'OVERDUE', 'VOID', 'REFUNDED')");
                });

            migrationBuilder.CreateTable(
                name: "OutboxMessage",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    aggregate_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    aggregate_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payload_version = table.Column<int>(type: "integer", nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    retry_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    last_error = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxMessage", x => x.event_id);
                    table.CheckConstraint("CK_OutboxMessage_status", "\"status\" IN ('PENDING', 'PUBLISHED', 'FAILED')");
                });

            migrationBuilder.CreateTable(
                name: "PaymentChannel",
                columns: table => new
                {
                    payment_channel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    provider_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    channel_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    display_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentChannel", x => x.payment_channel_id);
                    table.CheckConstraint("CK_PaymentChannel_channel_type", "\"channel_type\" IN ('ONLINE_GATEWAY')");
                    table.CheckConstraint("CK_PaymentChannel_provider_code", "\"provider_code\" IN ('PAYOS')");
                    table.CheckConstraint("CK_PaymentChannel_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
                });

            migrationBuilder.CreateTable(
                name: "PaymentWebhookEvent",
                columns: table => new
                {
                    payment_webhook_event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    provider_event_id = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    event_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: false),
                    signature_valid = table.Column<bool>(type: "boolean", nullable: false),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentWebhookEvent", x => x.payment_webhook_event_id);
                    table.CheckConstraint("CK_PaymentWebhookEvent_provider_code", "\"provider_code\" IN ('PAYOS')");
                    table.CheckConstraint("CK_PaymentWebhookEvent_status", "\"status\" IN ('RECEIVED', 'PROCESSED', 'REJECTED', 'FAILED')");
                });

            migrationBuilder.CreateTable(
                name: "ReconciliationBatch",
                columns: table => new
                {
                    reconciliation_batch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    period_start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    period_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReconciliationBatch", x => x.reconciliation_batch_id);
                    table.CheckConstraint("CK_ReconciliationBatch_period", "\"period_end\" > \"period_start\"");
                    table.CheckConstraint("CK_ReconciliationBatch_provider_code", "\"provider_code\" IN ('PAYOS')");
                    table.CheckConstraint("CK_ReconciliationBatch_status", "\"status\" IN ('OPEN', 'MATCHED', 'NEED_REVIEW', 'CLOSED')");
                });

            migrationBuilder.CreateTable(
                name: "InvoiceLine",
                columns: table => new
                {
                    invoice_line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    description_snapshot = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                    unit_price = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    source_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    source_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceLine", x => x.invoice_line_id);
                    table.CheckConstraint("CK_InvoiceLine_amounts", "\"quantity\" > 0 AND \"unit_price\" >= 0 AND \"amount\" >= 0");
                    table.ForeignKey(
                        name: "FK_InvoiceLine_Invoice_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "Invoice",
                        principalColumn: "invoice_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InvoiceStatusHistory",
                columns: table => new
                {
                    invoice_status_history_id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    to_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    reason = table.Column<string>(type: "text", nullable: true),
                    changed_by_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    changed_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                    changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceStatusHistory", x => x.invoice_status_history_id);
                    table.CheckConstraint("CK_InvoiceStatusHistory_changed_by_type", "\"changed_by_type\" IN ('SYSTEM', 'ACCOUNT', 'PROVIDER')");
                    table.CheckConstraint("CK_InvoiceStatusHistory_from_status", "\"from_status\" IS NULL OR \"from_status\" IN ('DRAFT', 'ISSUED', 'PARTIALLY_PAID', 'PAID', 'OVERDUE', 'VOID', 'REFUNDED')");
                    table.CheckConstraint("CK_InvoiceStatusHistory_to_status", "\"to_status\" IN ('DRAFT', 'ISSUED', 'PARTIALLY_PAID', 'PAID', 'OVERDUE', 'VOID', 'REFUNDED')");
                    table.ForeignKey(
                        name: "FK_InvoiceStatusHistory_Invoice_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "Invoice",
                        principalColumn: "invoice_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PaymentReminder",
                columns: table => new
                {
                    payment_reminder_id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reminder_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    scheduled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    triggered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentReminder", x => x.payment_reminder_id);
                    table.CheckConstraint("CK_PaymentReminder_reminder_type", "\"reminder_type\" IN ('UPCOMING_DUE', 'DUE', 'OVERDUE')");
                    table.CheckConstraint("CK_PaymentReminder_status", "\"status\" IN ('SCHEDULED', 'TRIGGERED', 'CANCELLED')");
                    table.ForeignKey(
                        name: "FK_PaymentReminder_Invoice_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "Invoice",
                        principalColumn: "invoice_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TenantPaymentConfiguration",
                columns: table => new
                {
                    tenant_payment_configuration_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_channel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    destination_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    destination_reference = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    secret_reference = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    verification_method = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    is_default = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantPaymentConfiguration", x => x.tenant_payment_configuration_id);
                    table.CheckConstraint("CK_TenantPaymentConfiguration_destination_type", "\"destination_type\" IN ('MERCHANT_ACCOUNT')");
                    table.CheckConstraint("CK_TenantPaymentConfiguration_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
                    table.CheckConstraint("CK_TenantPaymentConfiguration_verification_method", "\"verification_method\" IN ('WEBHOOK', 'PROVIDER_API')");
                    table.ForeignKey(
                        name: "FK_TenantPaymentConfiguration_PaymentChannel_payment_channel_id",
                        column: x => x.payment_channel_id,
                        principalTable: "PaymentChannel",
                        principalColumn: "payment_channel_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PaymentIntent",
                columns: table => new
                {
                    payment_intent_id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_channel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_payment_configuration_id = table.Column<Guid>(type: "uuid", nullable: true),
                    destination_reference_snapshot = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    client_request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    currency = table.Column<string>(type: "character(3)", maxLength: 3, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    provider_reference = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentIntent", x => x.payment_intent_id);
                    table.CheckConstraint("CK_PaymentIntent_requested_amount", "\"requested_amount\" > 0");
                    table.CheckConstraint("CK_PaymentIntent_status", "\"status\" IN ('CREATED', 'PENDING', 'SUCCEEDED', 'FAILED', 'CANCELLED', 'EXPIRED')");
                    table.ForeignKey(
                        name: "FK_PaymentIntent_Invoice_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "Invoice",
                        principalColumn: "invoice_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentIntent_PaymentChannel_payment_channel_id",
                        column: x => x.payment_channel_id,
                        principalTable: "PaymentChannel",
                        principalColumn: "payment_channel_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentIntent_TenantPaymentConfiguration_tenant_payment_con~",
                        column: x => x.tenant_payment_configuration_id,
                        principalTable: "TenantPaymentConfiguration",
                        principalColumn: "tenant_payment_configuration_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PaymentTransaction",
                columns: table => new
                {
                    payment_transaction_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_intent_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payment_channel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_transaction_id = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: true),
                    transaction_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    currency = table.Column<string>(type: "character(3)", maxLength: 3, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    failure_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentTransaction", x => x.payment_transaction_id);
                    table.CheckConstraint("CK_PaymentTransaction_amount", "\"amount\" > 0");
                    table.CheckConstraint("CK_PaymentTransaction_status", "\"status\" IN ('PENDING', 'SUCCEEDED', 'FAILED', 'REVERSED')");
                    table.CheckConstraint("CK_PaymentTransaction_transaction_type", "\"transaction_type\" IN ('PAYMENT', 'REFUND')");
                    table.ForeignKey(
                        name: "FK_PaymentTransaction_PaymentChannel_payment_channel_id",
                        column: x => x.payment_channel_id,
                        principalTable: "PaymentChannel",
                        principalColumn: "payment_channel_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentTransaction_PaymentIntent_payment_intent_id",
                        column: x => x.payment_intent_id,
                        principalTable: "PaymentIntent",
                        principalColumn: "payment_intent_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PaymentAllocation",
                columns: table => new
                {
                    payment_allocation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_transaction_id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    allocated_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    allocated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentAllocation", x => x.payment_allocation_id);
                    table.CheckConstraint("CK_PaymentAllocation_allocated_amount", "\"allocated_amount\" > 0");
                    table.ForeignKey(
                        name: "FK_PaymentAllocation_Invoice_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "Invoice",
                        principalColumn: "invoice_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentAllocation_PaymentTransaction_payment_transaction_id",
                        column: x => x.payment_transaction_id,
                        principalTable: "PaymentTransaction",
                        principalColumn: "payment_transaction_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Receipt",
                columns: table => new
                {
                    receipt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_transaction_id = table.Column<Guid>(type: "uuid", nullable: false),
                    receipt_number = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    issued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    object_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Receipt", x => x.receipt_id);
                    table.ForeignKey(
                        name: "FK_Receipt_Invoice_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "Invoice",
                        principalColumn: "invoice_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Receipt_PaymentTransaction_payment_transaction_id",
                        column: x => x.payment_transaction_id,
                        principalTable: "PaymentTransaction",
                        principalColumn: "payment_transaction_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReconciliationItem",
                columns: table => new
                {
                    reconciliation_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reconciliation_batch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_transaction_id = table.Column<Guid>(type: "uuid", nullable: true),
                    provider_transaction_id = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    provider_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    system_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    match_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    note = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReconciliationItem", x => x.reconciliation_item_id);
                    table.CheckConstraint("CK_ReconciliationItem_amounts", "\"provider_amount\" >= 0 AND (\"system_amount\" IS NULL OR \"system_amount\" >= 0)");
                    table.CheckConstraint("CK_ReconciliationItem_match_status", "\"match_status\" IN ('MATCHED', 'MISSING_SYSTEM', 'MISSING_PROVIDER', 'AMOUNT_MISMATCH')");
                    table.ForeignKey(
                        name: "FK_ReconciliationItem_PaymentTransaction_payment_transaction_id",
                        column: x => x.payment_transaction_id,
                        principalTable: "PaymentTransaction",
                        principalColumn: "payment_transaction_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReconciliationItem_ReconciliationBatch_reconciliation_batch~",
                        column: x => x.reconciliation_batch_id,
                        principalTable: "ReconciliationBatch",
                        principalColumn: "reconciliation_batch_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Refund",
                columns: table => new
                {
                    refund_id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    original_transaction_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    provider_refund_id = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: true),
                    requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Refund", x => x.refund_id);
                    table.CheckConstraint("CK_Refund_amount", "\"amount\" > 0");
                    table.CheckConstraint("CK_Refund_status", "\"status\" IN ('REQUESTED', 'APPROVED', 'PROCESSING', 'SUCCEEDED', 'FAILED', 'REJECTED')");
                    table.ForeignKey(
                        name: "FK_Refund_Invoice_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "Invoice",
                        principalColumn: "invoice_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Refund_PaymentTransaction_original_transaction_id",
                        column: x => x.original_transaction_id,
                        principalTable: "PaymentTransaction",
                        principalColumn: "payment_transaction_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChargeRule_tenant_id_charge_type_source_ref_id_effective_fr~",
                table: "ChargeRule",
                columns: new[] { "tenant_id", "charge_type", "source_ref_id", "effective_from" });

            migrationBuilder.CreateIndex(
                name: "IX_InboxMessage_status_received_at",
                table: "InboxMessage",
                columns: new[] { "status", "received_at" });

            migrationBuilder.CreateIndex(
                name: "IX_Invoice_invoice_number",
                table: "Invoice",
                column: "invoice_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Invoice_payee_type_payee_id_status",
                table: "Invoice",
                columns: new[] { "payee_type", "payee_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_Invoice_payer_type_payer_id_status",
                table: "Invoice",
                columns: new[] { "payer_type", "payer_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_Invoice_tenant_id_status",
                table: "Invoice",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLine_invoice_id",
                table: "InvoiceLine",
                column: "invoice_id");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceStatusHistory_invoice_id_changed_at",
                table: "InvoiceStatusHistory",
                columns: new[] { "invoice_id", "changed_at" });

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessage_status_occurred_at",
                table: "OutboxMessage",
                columns: new[] { "status", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocation_invoice_id",
                table: "PaymentAllocation",
                column: "invoice_id");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocation_payment_transaction_id_invoice_id",
                table: "PaymentAllocation",
                columns: new[] { "payment_transaction_id", "invoice_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentChannel_code",
                table: "PaymentChannel",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentIntent_client_request_id",
                table: "PaymentIntent",
                column: "client_request_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentIntent_invoice_id",
                table: "PaymentIntent",
                column: "invoice_id");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentIntent_payment_channel_id",
                table: "PaymentIntent",
                column: "payment_channel_id");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentIntent_provider_reference",
                table: "PaymentIntent",
                column: "provider_reference",
                unique: true,
                filter: "\"provider_reference\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentIntent_tenant_payment_configuration_id",
                table: "PaymentIntent",
                column: "tenant_payment_configuration_id");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentReminder_invoice_id",
                table: "PaymentReminder",
                column: "invoice_id");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransaction_payment_channel_id",
                table: "PaymentTransaction",
                column: "payment_channel_id");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransaction_payment_intent_id",
                table: "PaymentTransaction",
                column: "payment_intent_id");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransaction_provider_transaction_id",
                table: "PaymentTransaction",
                column: "provider_transaction_id",
                unique: true,
                filter: "\"provider_transaction_id\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransaction_status_created_at",
                table: "PaymentTransaction",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentWebhookEvent_provider_code_provider_event_id",
                table: "PaymentWebhookEvent",
                columns: new[] { "provider_code", "provider_event_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Receipt_invoice_id",
                table: "Receipt",
                column: "invoice_id");

            migrationBuilder.CreateIndex(
                name: "IX_Receipt_payment_transaction_id",
                table: "Receipt",
                column: "payment_transaction_id");

            migrationBuilder.CreateIndex(
                name: "IX_Receipt_receipt_number",
                table: "Receipt",
                column: "receipt_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationItem_payment_transaction_id",
                table: "ReconciliationItem",
                column: "payment_transaction_id");

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationItem_reconciliation_batch_id",
                table: "ReconciliationItem",
                column: "reconciliation_batch_id");

            migrationBuilder.CreateIndex(
                name: "IX_Refund_invoice_id",
                table: "Refund",
                column: "invoice_id");

            migrationBuilder.CreateIndex(
                name: "IX_Refund_original_transaction_id",
                table: "Refund",
                column: "original_transaction_id");

            migrationBuilder.CreateIndex(
                name: "IX_Refund_provider_refund_id",
                table: "Refund",
                column: "provider_refund_id",
                unique: true,
                filter: "\"provider_refund_id\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPaymentConfiguration_payment_channel_id",
                table: "TenantPaymentConfiguration",
                column: "payment_channel_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPaymentConfiguration_tenant_id_payment_channel_id",
                table: "TenantPaymentConfiguration",
                columns: new[] { "tenant_id", "payment_channel_id" },
                unique: true,
                filter: "\"is_default\" = TRUE AND \"status\" = 'ACTIVE'");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPaymentConfiguration_tenant_id_payment_channel_id_sta~",
                table: "TenantPaymentConfiguration",
                columns: new[] { "tenant_id", "payment_channel_id", "status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChargeRule");

            migrationBuilder.DropTable(
                name: "InboxMessage");

            migrationBuilder.DropTable(
                name: "InvoiceLine");

            migrationBuilder.DropTable(
                name: "InvoiceStatusHistory");

            migrationBuilder.DropTable(
                name: "OutboxMessage");

            migrationBuilder.DropTable(
                name: "PaymentAllocation");

            migrationBuilder.DropTable(
                name: "PaymentReminder");

            migrationBuilder.DropTable(
                name: "PaymentWebhookEvent");

            migrationBuilder.DropTable(
                name: "Receipt");

            migrationBuilder.DropTable(
                name: "ReconciliationItem");

            migrationBuilder.DropTable(
                name: "Refund");

            migrationBuilder.DropTable(
                name: "ReconciliationBatch");

            migrationBuilder.DropTable(
                name: "PaymentTransaction");

            migrationBuilder.DropTable(
                name: "PaymentIntent");

            migrationBuilder.DropTable(
                name: "Invoice");

            migrationBuilder.DropTable(
                name: "TenantPaymentConfiguration");

            migrationBuilder.DropTable(
                name: "PaymentChannel");
        }
    }
}
