"""Safety checks for the additive demo seed; live evidence is recorded separately."""
import unittest
from unittest.mock import AsyncMock, patch
import uuid

import seed_g2_demo as seed


class DemoSeedTests(unittest.IsolatedAsyncioTestCase):
    async def test_personal_data_model_blocks_legacy_cleartext_seed(self):
        connection=AsyncMock()
        connection.fetchval.return_value=True
        with self.assertRaisesRegex(RuntimeError,'Personal-data protection'):
            await seed.require_unprotected_seed_schema(connection)
        connection.execute.assert_not_called()

    async def test_company_cutover_or_wrong_registry_blocks_seed_without_public_fallback(self):
        tenant=uuid.uuid4()
        review={'confirmed_by':'Claude','tenant_id':str(tenant),'company_mode':'Isolated'}
        connection=AsyncMock()
        with patch.object(seed,'company_mode',return_value='Isolated'):
            for row in (None,{'status':'FAILED','schema_name':'t_'+tenant.hex},
                        {'status':'READY','schema_name':'t_'+uuid.uuid4().hex}):
                connection.fetchrow.return_value=row
                with self.assertRaises(RuntimeError):await seed.namespace(connection,tenant,review)
            connection.fetchrow.return_value={'status':'READY','schema_name':'t_'+tenant.hex}
            self.assertEqual('t_'+tenant.hex,await seed.namespace(connection,tenant,review))
        with patch.object(seed,'company_mode',return_value='Shared'):
            with self.assertRaises(RuntimeError):await seed.namespace(connection,tenant,review)
        connection.execute.assert_not_called()

    async def test_schema_drift_is_rejected_before_insert_and_conflicts_cannot_update(self):
        connection=AsyncMock()
        connection.fetch.return_value=[{'column_name':'id','udt_name':'uuid','is_nullable':'NO','column_default':None},
            {'column_name':'label','udt_name':'text','is_nullable':'NO','column_default':None}]
        connection.fetchval.return_value=['id']
        writer=seed.Writer({'test':connection})
        for values in ({'id':uuid.uuid4()},{'id':uuid.uuid4(),'label':'demo','retired_field':True}):
            with self.assertRaises(RuntimeError):await writer.insert('test','public','demo',**values)
        connection.execute.assert_not_called()
        connection.execute.return_value='INSERT 0 0'
        await writer.insert('test','public','demo',id=uuid.uuid4(),label='demo')
        sql=connection.execute.call_args.args[0]
        self.assertIn('ON CONFLICT ("id") DO NOTHING',sql)
        self.assertNotIn('DO UPDATE',sql)
        self.assertEqual(0,sum(writer.counts.values()))


if __name__=='__main__':unittest.main()
