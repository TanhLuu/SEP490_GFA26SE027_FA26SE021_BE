using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FlattenInvoicePayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                SELECT set_config('app.tenant_scope', 'system', true); -- row-level security would otherwise hide every tenant's rows
                LOCK TABLE "Invoice", "InvoiceLine", "PaymentTransaction", "PaymentAllocation" IN ACCESS EXCLUSIVE MODE;
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "Invoice" i LEFT JOIN "InvoiceLine" l USING(invoice_id)
                               GROUP BY i.invoice_id HAVING count(l.invoice_line_id) <> 1) THEN
                        RAISE EXCEPTION 'Billing flatten stopped: every invoice must have exactly one line.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "PaymentAllocation" GROUP BY payment_transaction_id HAVING count(*) > 1) THEN
                        RAISE EXCEPTION 'Billing flatten stopped: a transaction has multiple allocations.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "InvoiceLine" l JOIN "Invoice" i USING(invoice_id)
                               WHERE length(l.description_snapshot) > 200 OR btrim(l.description_snapshot) = '' OR l.amount <> i.subtotal) THEN
                        RAISE EXCEPTION 'Billing flatten stopped: invalid description or line subtotal; no data truncated.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "PaymentAllocation" a JOIN "PaymentTransaction" t USING(payment_transaction_id)
                               LEFT JOIN "PaymentIntent" p USING(payment_intent_id)
                               WHERE a.allocated_amount <> t.amount OR (p.invoice_id IS NOT NULL AND a.invoice_id <> p.invoice_id)) THEN
                        RAISE EXCEPTION 'Billing flatten stopped: allocation amount or invoice conflicts with its transaction.';
                    END IF;
                END $$;

                ALTER TABLE "Invoice" ADD COLUMN description character varying(200),
                    ADD COLUMN price_source_type character varying(50), ADD COLUMN price_source_id uuid;
                ALTER TABLE "PaymentTransaction" ADD COLUMN invoice_id uuid;
                UPDATE "Invoice" i SET description = l.description_snapshot,
                    price_source_type = l.source_type, price_source_id = l.source_id
                    FROM "InvoiceLine" l WHERE l.invoice_id = i.invoice_id;
                -- Failed/unallocated attempts still have an unambiguous invoice through their intent.
                UPDATE "PaymentTransaction" t SET invoice_id = coalesce(
                    (SELECT a.invoice_id FROM "PaymentAllocation" a WHERE a.payment_transaction_id = t.payment_transaction_id),
                    (SELECT p.invoice_id FROM "PaymentIntent" p WHERE p.payment_intent_id = t.payment_intent_id));
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "PaymentTransaction" t LEFT JOIN "Invoice" i USING(invoice_id)
                               WHERE t.invoice_id IS NULL OR i.invoice_id IS NULL) THEN
                        RAISE EXCEPTION 'Billing flatten stopped: transaction has no resolvable invoice.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "Invoice" i WHERE i.paid_amount <>
                               (SELECT coalesce(sum(t.amount), 0) FROM "PaymentTransaction" t
                                WHERE t.invoice_id = i.invoice_id AND t.transaction_type = 'PAYMENT' AND t.status = 'SUCCEEDED')) THEN
                        RAISE EXCEPTION 'Billing flatten stopped: invoice paid amount differs from successful transactions.';
                    END IF;
                END $$;
                ALTER TABLE "Invoice" ALTER COLUMN description SET NOT NULL, ALTER COLUMN price_source_type SET NOT NULL;
                ALTER TABLE "PaymentTransaction" ALTER COLUMN invoice_id SET NOT NULL;
                DROP TABLE "PaymentAllocation";
                DROP TABLE "InvoiceLine";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransaction_invoice_id",
                table: "PaymentTransaction",
                column: "invoice_id");

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentTransaction_Invoice_invoice_id",
                table: "PaymentTransaction",
                column: "invoice_id",
                principalTable: "Invoice",
                principalColumn: "invoice_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PaymentTransaction_Invoice_invoice_id",
                table: "PaymentTransaction");

            migrationBuilder.DropIndex(
                name: "IX_PaymentTransaction_invoice_id",
                table: "PaymentTransaction");

            migrationBuilder.CreateTable(
                name: "InvoiceLine",
                columns: table => new
                {
                    invoice_line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    description_snapshot = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                    source_id = table.Column<Guid>(type: "uuid", nullable: true),
                    source_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    unit_price = table.Column<decimal>(type: "numeric(18,2)", nullable: false)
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
                name: "PaymentAllocation",
                columns: table => new
                {
                    payment_allocation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    allocated_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    allocated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_transaction_id = table.Column<Guid>(type: "uuid", nullable: false)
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

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLine_invoice_id",
                table: "InvoiceLine",
                column: "invoice_id");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocation_invoice_id",
                table: "PaymentAllocation",
                column: "invoice_id");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocation_payment_transaction_id_invoice_id",
                table: "PaymentAllocation",
                columns: new[] { "payment_transaction_id", "invoice_id" },
                unique: true);
            migrationBuilder.Sql("""
                SELECT set_config('app.tenant_scope', 'system', true); -- row-level security would otherwise hide every tenant's rows
                INSERT INTO "InvoiceLine" (invoice_line_id, invoice_id, description_snapshot, quantity, unit_price, amount, source_type, source_id)
                SELECT invoice_id, invoice_id, description, 1, subtotal, subtotal, price_source_type, price_source_id FROM "Invoice";
                INSERT INTO "PaymentAllocation" (payment_allocation_id, payment_transaction_id, invoice_id, allocated_amount, allocated_at)
                SELECT payment_transaction_id, payment_transaction_id, invoice_id, amount, coalesce(verified_at, created_at)
                FROM "PaymentTransaction" WHERE transaction_type = 'PAYMENT' AND status = 'SUCCEEDED';
                """);

            migrationBuilder.DropColumn(
                name: "invoice_id",
                table: "PaymentTransaction");

            migrationBuilder.DropColumn(
                name: "description",
                table: "Invoice");

            migrationBuilder.DropColumn(
                name: "price_source_id",
                table: "Invoice");

            migrationBuilder.DropColumn(
                name: "price_source_type",
                table: "Invoice");

        }
    }
}
