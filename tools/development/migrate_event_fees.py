"""Copy effective ACTIVE event prices from Billing to Community tenant schemas.

Preview is read-only. Apply after AddEventFeeAmount and BEFORE RemoveChargeRules.
Only event fees are updated; no invoices, registrations or payment states change.
"""
import argparse
import asyncio
import json
import os
from pathlib import Path

import asyncpg
from seed_g2_demo import pgpass_password


async def run(options):
    if os.environ.get('BIZCONNECT_ENVIRONMENT') != 'Development':
        raise RuntimeError('Explicit Development environment required.')
    password = pgpass_password(options.pgpass)
    connections = []
    try:
        for database in ('billing_payment_db', 'community_event_db'):
            connections.append(await asyncpg.connect(
                host='127.0.0.1', port=5432, user='postgres', password=password, database=database))
        billing, community = connections
        async with billing.transaction(isolation='repeatable_read', readonly=True):
            rules = await billing.fetch('''
                SELECT tenant_id, source_ref_id, amount FROM public."ChargeRule"
                WHERE charge_type='EVENT_FEE' AND status='ACTIVE'
                  AND effective_from <= now() AND (effective_to IS NULL OR now() < effective_to)
                ORDER BY tenant_id, source_ref_id
            ''')
        async with community.transaction(isolation='serializable', readonly=not options.apply):
            await community.execute("SET LOCAL lock_timeout='10s'")
            changes, seen = [], set()
            for rule in rules:
                tenant, event_id, amount = rule['tenant_id'], rule['source_ref_id'], rule['amount']
                key = (tenant, event_id)
                if key in seen:
                    raise RuntimeError(f'Multiple effective fee rules for event {event_id}; nothing applied.')
                seen.add(key)
                if amount != amount.to_integral_value() or not 1000 <= amount <= 50000000:
                    raise RuntimeError(f'Invalid fee for event {event_id}; nothing applied.')
                schema = 't_' + tenant.hex
                registry = await community.fetchrow(
                    'SELECT schema_name,status FROM public.community_tenant_schemas WHERE tenant_id=$1', tenant)
                if registry is None or registry['status'] != 'READY' or registry['schema_name'] != schema:
                    raise RuntimeError(f'Community tenant {tenant} schema is not READY; nothing applied.')
                lock = ' FOR UPDATE' if options.apply else ''
                event = await community.fetchrow(
                    f'SELECT payment_required,fee_amount FROM "{schema}".events '
                    f'WHERE event_id=$1 AND tenant_id=$2{lock}', event_id, tenant)
                if event is None or not event['payment_required']:
                    raise RuntimeError(f'Paid event {event_id} not found; nothing applied.')
                if event['fee_amount'] == amount:
                    continue
                if event['fee_amount'] is not None:
                    raise RuntimeError(f'Event {event_id} already has a different fee; nothing applied.')
                changes.append({'tenantId': str(tenant), 'eventId': str(event_id), 'amount': str(amount)})
                if options.apply:
                    await community.execute(
                        f'UPDATE "{schema}".events SET fee_amount=$1,version=version+1,updated_at=now() '
                        'WHERE event_id=$2 AND tenant_id=$3', amount, event_id, tenant)
            # Missing rules also require review: otherwise a published paid event could stop admitting invoices.
            for tenant in await community.fetch("SELECT tenant_id,schema_name FROM public.community_tenant_schemas WHERE status='READY'"):
                schema = 't_' + tenant['tenant_id'].hex
                if tenant['schema_name'] != schema:
                    raise RuntimeError('Invalid tenant schema name; nothing applied.')
                missing = await community.fetchval(
                    f'SELECT count(*) FROM "{schema}".events WHERE payment_required AND fee_amount IS NULL')
                planned = sum(1 for row in changes if row['tenantId'] == str(tenant['tenant_id']))
                if missing > (0 if options.apply else planned):
                    raise RuntimeError(f'Tenant {tenant["tenant_id"]} has paid events without a price; nothing applied.')
        print(json.dumps({'applied': options.apply, 'eventCount': len(changes), 'events': changes}, indent=2))
    finally:
        for connection in connections:
            await connection.close()


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--pgpass', type=Path, required=True)
    parser.add_argument('--apply', action='store_true')
    asyncio.run(run(parser.parse_args()))
