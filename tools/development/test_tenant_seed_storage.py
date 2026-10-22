import importlib.util
from pathlib import Path
import unittest
import uuid

spec=importlib.util.spec_from_file_location('tenant_seed_storage',Path(__file__).with_name('tenant_seed_storage.py'))
storage=importlib.util.module_from_spec(spec);spec.loader.exec_module(storage)


class Connection:
    def __init__(self,row):self.row=row
    async def fetchval(self,sql):return True
    async def fetchrow(self,sql,tenant):return self.row


class StorageTests(unittest.IsolatedAsyncioTestCase):
    async def test_ready_schema_is_selected_for_the_exact_tenant(self):
        tenant=uuid.uuid4();schema='t_'+tenant.hex
        self.assertEqual(schema,await storage.community_schema(Connection({'schema_name':schema,'status':'READY'}),tenant))

    async def test_missing_failed_or_other_tenant_schema_never_falls_back_to_public(self):
        tenant=uuid.uuid4()
        for row in (None,{'schema_name':'t_'+tenant.hex,'status':'FAILED'},{'schema_name':'t_'+uuid.uuid4().hex,'status':'READY'}):
            with self.assertRaises(RuntimeError):await storage.community_schema(Connection(row),tenant)
        class MissingRegistry(Connection):
            async def fetchval(self,sql):return False
        with self.assertRaises(RuntimeError):await storage.community_schema(MissingRegistry(None),tenant)

    async def test_pending_company_ai_notification_cutover_requires_owner_handoff(self):
        tenant=uuid.uuid4()
        with self.assertRaises(RuntimeError):storage.reviewed_shared_services({},tenant)
        review={'confirmed_by':'Claude','tenant_id':str(tenant),'databases':{k:{'mode':'Shared','schema':'public'} for k in ('company_membership_db','ai_db','notification_db')}}
        storage.reviewed_shared_services(review,tenant)
        review['databases']['company_membership_db']={'mode':'Isolated','schema':'t_'+tenant.hex}
        with self.assertRaises(RuntimeError):storage.reviewed_shared_services(review,tenant)


if __name__=='__main__':unittest.main()
