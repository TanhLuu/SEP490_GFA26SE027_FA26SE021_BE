"""G2 PostgreSQL verification; --authorized permits only this disposable test container."""
import argparse
import json
import os
from pathlib import Path
import re
import secrets
import socket
import subprocess
import tempfile
import time
import unittest
import uuid

import asyncpg

ROOT = Path(__file__).resolve().parents[2]
SERVICES = ('billing-payment', 'notification', 'insights-audit', 'iam', 'platform-tenant')
SOURCE = ROOT / 'services/company-membership-service/src/BizConnect.CompanyMembership.Infrastructure/Persistence/Migrations/20261021110000_EnableTenantRowSecurity.cs'


class ReferenceTests(unittest.TestCase):
    def test_every_migration_keeps_the_exact_reference_up_and_down(self):
        blocks = re.findall(r'migrationBuilder.Sql\("""\s*\n(.*?)\n"""\);', SOURCE.read_text(), re.S)
        self.assertEqual(len(blocks), 2)
        for service in SERVICES:
            files = list((ROOT / f'services/{service}-service/src').glob('*.Infrastructure/Persistence/Migrations/20261021210000_EnableTenantRowSecurity.cs'))
            self.assertEqual(len(files), 1)
            self.assertEqual(blocks, re.findall(r'migrationBuilder.Sql\("""\s*\n(.*?)\n"""\);', files[0].read_text(), re.S))


class PostgresTests(unittest.IsolatedAsyncioTestCase):
    @classmethod
    def setUpClass(cls):
        if os.environ.get('BIZCONNECT_TENANCY_TESTS_AUTHORIZED') != '1':
            raise RuntimeError('Explicit authorization required; tests never use application databases.')
        cls.name = 'bizconnect-g2-rls-test-' + uuid.uuid4().hex[:12]
        cls.password = secrets.token_hex(32)
        cls.directory = tempfile.TemporaryDirectory(prefix='bizconnect-g2-rls-')
        envfile = Path(cls.directory.name) / 'postgres.env'
        envfile.write_text('POSTGRES_PASSWORD=' + cls.password + '\n'); envfile.chmod(0o600)
        with socket.socket() as sock:
            sock.bind(('127.0.0.1', 0)); cls.port = sock.getsockname()[1]
        started = subprocess.run(['docker', 'run', '-d', '--name', cls.name, '--label', 'bizconnect.purpose=g2-rls-test',
            '-p', f'127.0.0.1:{cls.port}:5432', '--env-file', str(envfile), 'postgres:18'], capture_output=True)
        if started.returncode:
            cls.directory.cleanup(); raise RuntimeError('Isolated PostgreSQL could not start; raw diagnostics withheld.')
        cls.container_id = started.stdout.decode().strip()
        cls.addClassCleanup(cls.cleanup_container)
        for _ in range(60):
            if subprocess.run(['docker', 'exec', cls.name, 'pg_isready', '-U', 'postgres', '-q'], capture_output=True).returncode == 0: break
            time.sleep(1)
        else: raise RuntimeError('Isolated PostgreSQL readiness timed out.')

    @classmethod
    def cleanup_container(cls):
        inspected = subprocess.run(['docker', 'inspect', cls.name], capture_output=True)
        if inspected.returncode == 0:
            state = json.loads(inspected.stdout)[0]
            if state['Id'] != cls.container_id or state['Config']['Labels'].get('bizconnect.purpose') != 'g2-rls-test':
                raise RuntimeError('Test container identity mismatch; preserved.')
            removed = subprocess.run(['docker', 'rm', '-f', '-v', cls.name], capture_output=True)
            if removed.returncode: raise RuntimeError('Isolated container cleanup failed.')
        cls.directory.cleanup()

    async def test_service_owner_isolation_write_guard_null_rows_scope_switch_and_down(self):
        admin = await asyncpg.connect(host='127.0.0.1', port=self.port, user='postgres', password=self.password, database='postgres')
        service_password = secrets.token_hex(32)
        try:
            await admin.execute("CREATE ROLE g2_service LOGIN NOSUPERUSER NOBYPASSRLS PASSWORD '" + service_password + "'")
            for index, service in enumerate(SERVICES):
                with self.subTest(service=service):
                    schema = 'service_' + str(index)
                    await admin.execute(f'CREATE SCHEMA {schema} AUTHORIZATION g2_service')
                    connection = await asyncpg.connect(host='127.0.0.1', port=self.port, user='g2_service', password=service_password, database='postgres')
                    try:
                        await connection.execute(f'SET search_path TO {schema}')
                        self.assertFalse(await connection.fetchval("SELECT rolsuper OR rolbypassrls FROM pg_roles WHERE rolname=current_user"))
                        await connection.execute('CREATE TABLE snake (tenant_id uuid, label text); CREATE TABLE camel ("TenantId" uuid NOT NULL, label text); CREATE TABLE shared (label text)')
                        a, b = uuid.uuid4(), uuid.uuid4()
                        await connection.executemany('INSERT INTO snake VALUES ($1,$2)', [(a, 'a'), (b, 'b'), (None, 'global')])
                        await connection.executemany('INSERT INTO camel VALUES ($1,$2)', [(a, 'a'), (b, 'b')])
                        up = (ROOT / f'tools/development/g2-rls/{service}/up.sql').read_text()
                        await connection.execute(up); await connection.execute(up)
                        await connection.execute("SELECT set_config('app.tenant_scope','tenant',false),set_config('app.tenant_id',$1,false)", str(a))
                        self.assertEqual(['a', 'global'], await connection.fetchval('SELECT array_agg(label ORDER BY label) FROM snake'))
                        self.assertEqual(['a'], await connection.fetchval('SELECT array_agg(label) FROM camel'))
                        with self.assertRaises(asyncpg.InsufficientPrivilegeError): await connection.execute('INSERT INTO camel VALUES ($1,$2)', b, 'blocked')
                        self.assertEqual('UPDATE 0', await connection.execute("UPDATE snake SET label='blocked' WHERE tenant_id=$1", b))
                        with self.assertRaises(asyncpg.InsufficientPrivilegeError): await connection.execute('UPDATE camel SET "TenantId"=$1', b)
                        await connection.execute("SELECT set_config('app.tenant_id',$1,false)", str(b))
                        self.assertEqual(['b'], await connection.fetchval('SELECT array_agg(label) FROM camel'))
                        await connection.execute("SELECT set_config('app.tenant_scope','system',false),set_config('app.tenant_id','',false)")
                        self.assertEqual(3, await connection.fetchval('SELECT count(*) FROM snake'))
                        down = (ROOT / f'tools/development/g2-rls/{service}/down.sql').read_text()
                        await connection.execute(down); await connection.execute(down)
                        await connection.execute("SELECT set_config('app.tenant_scope','tenant',false),set_config('app.tenant_id',$1,false)", str(a))
                        self.assertEqual(2, await connection.fetchval('SELECT count(*) FROM camel'))
                    finally: await connection.close()
        finally: await admin.close()

    async def test_role_transfer_only_moves_service_owned_public_objects(self):
        admin = await asyncpg.connect(host='127.0.0.1', port=self.port, user='postgres', password=self.password, database='postgres')
        roles = ('billing_payment_user', 'notification_user', 'insights_audit_user', 'iam_user', 'platform_tenant_user')
        databases = ('billing_payment_db', 'notification_db', 'insights_audit_db', 'iam_db', 'platform_tenant_db')
        try:
            for service, role, database in zip(SERVICES, roles, databases):
                with self.subTest(service=service):
                    await admin.execute('CREATE DATABASE ' + database)
                    connection = await asyncpg.connect(host='127.0.0.1', port=self.port, user='postgres', password=self.password, database=database)
                    try:
                        await connection.execute('CREATE TABLE public.probe (id serial PRIMARY KEY, tenant_id uuid); CREATE SCHEMA untouched; CREATE TABLE untouched.probe (id int)')
                        sql = (ROOT / f'tools/development/g2-rls/{service}/role.sql').read_text()
                        await connection.execute(sql); await connection.execute(sql)
                        self.assertEqual(role, await connection.fetchval("SELECT pg_get_userbyid(relowner) FROM pg_class WHERE oid='public.probe'::regclass"))
                        self.assertEqual('postgres', await connection.fetchval("SELECT pg_get_userbyid(relowner) FROM pg_class WHERE oid='untouched.probe'::regclass"))
                        self.assertFalse(await connection.fetchval('SELECT rolsuper OR rolbypassrls OR rolcreatedb OR rolcreaterole FROM pg_roles WHERE rolname=$1', role))
                    finally: await connection.close()
        finally: await admin.close()


if __name__ == '__main__':
    parser = argparse.ArgumentParser(); parser.add_argument('--authorized', action='store_true')
    args, remaining = parser.parse_known_args()
    if args.authorized: os.environ['BIZCONNECT_TENANCY_TESTS_AUTHORIZED'] = '1'
    unittest.main(argv=[__file__, *remaining])
