"""Records a verified PayOS payment for an ISSUED invoice exactly as PaymentSettlementActions.AcceptPayment does:
intent SUCCEEDED, transaction, invoice PAID, receipt, status history and the billing.invoice.status_changed.v1 outbox event.
The order code has letters so the PayOS synchronization worker (numeric codes only) never queries it."""
import json
import random
import uuid
from datetime import timedelta

import db


async def payee_account(c, inv):
    if inv["payee_type"] == "PLATFORM":
        row = await c.fetchrow("""select payout_account_id, merchant_id from "PayoutAccount" where scope_type='PLATFORM' and status='ACTIVE'
                                  and review_status='APPROVED' order by updated_at desc limit 1""")
    else:
        row = await c.fetchrow("""select payout_account_id, merchant_id from "PayoutAccount" where scope_type='TENANT' and tenant_id=$1
                                  and status='ACTIVE' and review_status='APPROVED' order by updated_at desc limit 1""", inv["tenant_id"])
    if row is None:
        raise RuntimeError(f"no active approved payout account for invoice {inv['invoice_id']}")
    return row


async def settle(invoice_id, paid_at=None, seed=None):
    rng = random.Random(seed or str(invoice_id))
    c = await db.connect("billing_payment_db")
    try:
        async with c.transaction():
            inv = await c.fetchrow('select * from "Invoice" where invoice_id=$1 for update', uuid.UUID(str(invoice_id)))
            if inv is None:
                raise RuntimeError("invoice not found " + str(invoice_id))
            if inv["status"] == "PAID":
                return "already"
            if inv["status"] != "ISSUED" or inv["paid_amount"] != 0:
                raise RuntimeError(f"invoice {invoice_id} is {inv['status']}")
            acct = await payee_account(c, inv)
            now = db.now()
            paid = paid_at or now
            created = max(inv["issued_at"], paid - timedelta(minutes=2))
            amount = inv["total_amount"]
            intent = uuid.uuid4()
            order = "BC" + paid.strftime("%y%m%d") + f"{rng.randint(0, 99999999):08d}"
            reference = "FT" + paid.strftime("%y%j") + f"{rng.randint(0, 9999999999):010d}"
            link = uuid.uuid4().hex
            details = {"createdAt": created.isoformat(), "cancelledAt": None, "description": "BC" + intent.hex[:7].upper(),
                       "transactions": [{"amount": int(amount), "reference": reference, "occurredAt": paid.isoformat()}],
                       "paymentLinkId": link, "amountRemaining": 0, "cancellationReason": None}
            await c.execute("""insert into "PaymentIntent"(payment_intent_id, invoice_id, payout_account_id, destination_reference_snapshot,
                client_request_id, requested_amount, status, provider_reference, expires_at, created_at, updated_at, checkout_url,
                provider_amount_paid, provider_status, provider_details, provider_synced_at)
                values($1,$2,$3,$4,$5,$6,'SUCCEEDED',$7,$8,$9,$10,null,$6,'PAID',$11,$10)""",
                            intent, inv["invoice_id"], acct["payout_account_id"], acct["merchant_id"], uuid.uuid4(), amount, order,
                            inv["due_at"], created, now, details)
            tx = uuid.uuid4()
            await c.execute("""insert into "PaymentTransaction"(payment_transaction_id, payment_intent_id, payout_account_id, provider_transaction_id,
                transaction_type, amount, status, occurred_at, verified_at, created_at, invoice_id)
                values($1,$2,$3,$4,'PAYMENT',$5,'SUCCEEDED',$6,$7,$7,$8)""",
                            tx, intent, acct["payout_account_id"], "PAYOS-" + reference, amount, paid, now, inv["invoice_id"])
            await c.execute("""update "Invoice" set paid_amount=total_amount, status='PAID', paid_at=$2, updated_at=$3, version=version+1
                               where invoice_id=$1""", inv["invoice_id"], paid, now)
            await c.execute("""insert into "Receipt"(receipt_id, invoice_id, payment_transaction_id, receipt_number, issued_at)
                               values($1,$2,$3,$4,$5)""", uuid.uuid4(), inv["invoice_id"], tx, "RC-" + tx.hex, now)
            await c.execute("""insert into "InvoiceStatusHistory"(invoice_status_history_id, invoice_id, from_status, to_status, reason,
                               changed_by_type, changed_by_id, changed_at) values($1,$2,'ISSUED','PAID','Verified PAYOS payment','PROVIDER',null,$3)""",
                            uuid.uuid4(), inv["invoice_id"], now)
            ev = uuid.uuid4()
            payload = {"payeeId": str(inv["payee_id"]) if inv["payee_id"] else None, "payerId": str(inv["payer_id"]),
                       "sourceId": str(inv["source_id"]), "tenantId": str(inv["tenant_id"]), "toStatus": "PAID",
                       "invoiceId": str(inv["invoice_id"]), "payeeType": inv["payee_type"], "payerType": inv["payer_type"],
                       "fromStatus": "ISSUED", "occurredAt": now.isoformat(), "sourceType": inv["source_type"]}
            await c.execute("""insert into "OutboxMessage"(event_id, event_type, aggregate_type, aggregate_id, payload_version, payload,
                               occurred_at, published_at, status, retry_count, last_error)
                               values($1,'billing.invoice.status_changed.v1','Invoice',$2,1,$3,$4,null,'PENDING',0,null)""",
                            ev, inv["invoice_id"], payload, now)
            return "paid"
    finally:
        await c.close()


if __name__ == "__main__":
    import sys
    for i in sys.argv[1:]:
        print(i, db.run(settle(i)))
