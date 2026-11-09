"""Add the PAID demo term to [DEMO G2] members seeded before seed_g2_demo created one.

Only ACTIVE or SUSPENDED imported G2 members without any PAID term are touched; the term covers the
membership's own starts_at/ends_at. Insert-only and idempotent; preview (rollback) unless --apply.
Works with personal-data protection enabled: no Company or IAM row is read or written.
"""
import argparse
import asyncio
import json
import os
from pathlib import Path
import uuid

import asyncpg
from g2_paid_terms import current_offer, demo_account, paid_term, uid
from seed_g2_demo import Writer, pgpass_password

DATABASES = ('company_membership_db', 'billing_payment_db')


async def run(options):
    if os.environ.get('BIZCONNECT_ENVIRONMENT') != 'Development':
        raise RuntimeError('Explicit Development environment required.')
    tenant = uuid.UUID(options.tenant)
    password = pgpass_password(options.pgpass)
    connections, transactions = {}, {}
    try:
        for database in DATABASES:
            connection = await asyncpg.connect(host='127.0.0.1', port=5432, user='postgres', password=password, database=database)
            connections[database] = connection
            transactions[database] = connection.transaction()
            await transactions[database].start()
            await connection.execute("SET LOCAL lock_timeout='10s'")
        company = connections['company_membership_db']
        row = await company.fetchrow('SELECT schema_name, status FROM public.membership_tenant_schemas WHERE tenant_id=$1 FOR SHARE', tenant)
        if row is None or row['status'] != 'READY' or row['schema_name'] != 't_' + tenant.hex:
            raise RuntimeError('Tenant Company schema is not READY.')
        storage = row['schema_name']
        writer = Writer(connections)
        payout = await demo_account(connections['billing_payment_db'], writer, tenant)
        patched = []
        for index in range(20):
            member = uid(f'member:{tenant}:{index}')
            membership = await company.fetchrow(
                f'SELECT company_id, package_id, status, starts_at, ends_at FROM "{storage}"."Membership" '
                f"WHERE membership_id=$1 AND source_type='ADMIN_IMPORT'", member)
            if membership is None or membership['status'] not in ('ACTIVE', 'SUSPENDED') or membership['starts_at'] is None:
                continue
            if membership['company_id'] != uid(f'company:{index}'):
                raise RuntimeError('Membership does not belong to its G2 demo company; no row written.')
            if await company.fetchval(f'SELECT count(*) FROM "{storage}"."MembershipPackageSubscription" WHERE membership_id=$1 AND status=\'PAID\'', member):
                continue
            version, price = await current_offer(company, storage, membership['package_id'])
            await paid_term(writer, storage, tenant, index, member, membership['company_id'], version, price,
                            membership['starts_at'], membership['ends_at'], payout)
            patched.append(str(member))
        if options.apply:
            for database in ('billing_payment_db', 'company_membership_db'):
                await transactions.pop(database).commit()
        report = {'applied': options.apply, 'tenant_id': str(tenant), 'members_patched': len(patched),
                  'new_rows': dict(writer.counts), 'only_inserts': True}
        print(json.dumps(report, indent=2))
    finally:
        for tx in transactions.values():
            try:
                await tx.rollback()
            except Exception:
                pass
        for connection in connections.values():
            await connection.close()


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--apply', action='store_true')
    parser.add_argument('--tenant', required=True)
    parser.add_argument('--pgpass', type=Path, required=True)
    asyncio.run(run(parser.parse_args()))
