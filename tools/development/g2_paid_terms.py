"""Paid demo package terms for the [DEMO G2] imported members.

Restoring a suspended member, renewing or changing its package all require a PAID term backed by a
Billing invoice. Imported demo members therefore get one term, aligned with their membership dates,
with a PAID demo invoice. Every row is marked as demo data: the merchant, provider transaction and
receipt are not real and no money moved. Insert-only and deterministic (ON CONFLICT DO NOTHING).
"""
from datetime import datetime, timedelta, timezone
from decimal import Decimal
import uuid

NS = uuid.UUID('3f209046-906e-4dab-8457-87422373ca5f')
MARK = '[DEMO G2]'
DEMO_MERCHANT = 'DEMO-NOT-A-REAL-MERCHANT'


def uid(value):
    return uuid.uuid5(NS, value)


async def demo_account(billing, writer, tenant):
    """Keyless INACTIVE payout account that demo history points to; it can never take real payments."""
    account = await billing.fetchval('SELECT payout_account_id FROM "PayoutAccount" WHERE tenant_id = $1 AND merchant_id = $2', tenant, DEMO_MERCHANT)
    if account is None:
        account, now = uid(f'payout:{tenant}'), datetime.now(timezone.utc)
        await writer.insert('billing_payment_db', 'public', 'PayoutAccount', payout_account_id=account, scope_type='TENANT', tenant_id=tenant,
                            merchant_id=DEMO_MERCHANT, credential_ciphertext=b'', credential_key_version='', status='INACTIVE',
                            created_at=now, updated_at=now, version=uid(f'payout-version:{tenant}'))
    return account


async def current_offer(company, storage, package):
    row = await company.fetchrow(
        f'SELECT v.package_version_id, v.price FROM "{storage}"."MembershipPackage" p '
        f'JOIN "{storage}"."MembershipPackageVersion" v ON v.package_version_id = p.current_version_id WHERE p.package_id = $1',
        package)
    if row is None:
        raise RuntimeError('Current package version required for the paid demo term.')
    return row['package_version_id'], Decimal(row['price'])


async def paid_term(writer, storage, tenant, index, member, company_id, version, price, starts, ends, account):
    """One PAID term covering [starts, ends) with its PAID demo invoice, payment and receipt."""
    term = uid(f'term:{tenant}:{index}')
    invoice = uid(f'invoice:{tenant}:{index}')
    intent = uid(f'intent:{tenant}:{index}')
    transaction = uid(f'transaction:{tenant}:{index}')
    paid_at = starts
    note = f'{MARK} Thanh toán mô phỏng cho hội viên nhập sẵn, không có giao dịch thật.'
    await writer.insert('billing_payment_db', 'public', 'Invoice', invoice_id=invoice, tenant_id=tenant,
                        payer_type='COMPANY', payer_id=company_id, payee_type='TENANT', payee_id=tenant,
                        source_type='MEMBERSHIP_FEE', source_id=term, invoice_number=f'DEMO-G2-{index + 1:03d}',
                        description=f'{MARK} Phí gói hội viên', price_source_type='MEMBERSHIP_PACKAGE_VERSION', price_source_id=version,
                        subtotal=price, total_amount=price, paid_amount=price, status='PAID', issued_at=paid_at,
                        due_at=paid_at + timedelta(hours=2), paid_at=paid_at, created_at=paid_at, updated_at=paid_at, version=1)
    await writer.insert('billing_payment_db', 'public', 'InvoiceStatusHistory',
                        invoice_status_history_id=uid(f'invoice-history:{tenant}:{index}'), invoice_id=invoice,
                        from_status='ISSUED', to_status='PAID', reason=note, changed_by_type='SYSTEM', changed_at=paid_at)
    await writer.insert('billing_payment_db', 'public', 'PaymentIntent', payment_intent_id=intent, invoice_id=invoice,
                        payout_account_id=account, destination_reference_snapshot=DEMO_MERCHANT,
                        client_request_id=uid(f'payment-request:{tenant}:{index}'), requested_amount=price, status='SUCCEEDED',
                        provider_status='PAID', provider_amount_paid=price, provider_synced_at=paid_at,
                        expires_at=paid_at + timedelta(hours=2), created_at=paid_at, updated_at=paid_at)
    await writer.insert('billing_payment_db', 'public', 'PaymentTransaction', payment_transaction_id=transaction,
                        invoice_id=invoice, payment_intent_id=intent, payout_account_id=account, provider_transaction_id=f'DEMO-G2-TRANSACTION-{index + 1}',
                        transaction_type='PAYMENT', amount=price, status='SUCCEEDED', occurred_at=paid_at, verified_at=paid_at,
                        created_at=paid_at)
    await writer.insert('billing_payment_db', 'public', 'Receipt', receipt_id=uid(f'receipt:{tenant}:{index}'), invoice_id=invoice,
                        payment_transaction_id=transaction, receipt_number=f'DEMO-G2-RECEIPT-{index + 1}', issued_at=paid_at)
    await writer.insert('company_membership_db', storage, 'MembershipPackageSubscription', subscription_id=term,
                        membership_id=member, package_version_id=version, client_request_id=uid(f'package-purchase:{tenant}:{index}'),
                        billing_invoice_id=invoice, status='PAID', due_at=paid_at + timedelta(hours=2), starts_at=starts,
                        ends_at=ends, created_at=paid_at, operation='PURCHASE', purchase_kind='NEW_PURCHASE')
