import asyncio
from contextlib import asynccontextmanager
from types import SimpleNamespace
from unittest.mock import patch
from uuid import uuid4

from app.core.config import Settings
from app.features.execution.langchain_adapters import LangChainOpenAiTransport
from app.features.execution.schemas import Message
from app.providers.model_selector import SelectedModel


def test_chat_schema_is_bound_through_langchain_without_relaying_json_drafts():
    recorded=[]
    class Chat:
        def __init__(self,**kwargs):recorded.append(kwargs)
        def bind(self,**kwargs):recorded.append(kwargs);return self
        async def ainvoke(self,messages):
            assert messages[-1].content=='Read this source'
            return SimpleNamespace(content='{"sections":[]}',response_metadata={'finish_reason':'stop'})
        async def astream(self,messages):raise AssertionError('Structured drafts must not stream')
    class Capacity:
        @asynccontextmanager
        async def hold(self,key):yield
    schema={'type':'object','properties':{'sections':{'type':'array'}},'required':['sections']}
    async def run():
        transport=LangChainOpenAiTransport(Settings(),Capacity())
        selection=SelectedModel(uuid4(),uuid4(),'test','http://127.0.0.1:11434',768)
        async def delta(text):raise AssertionError('No draft may leave the validator')
        result=await transport.complete(selection,(Message(role='user',content='Read this source'),),response_schema=schema,on_delta=delta)
        assert result.content=='{"sections":[]}' and result.finish_reason=='stop'
    with patch('langchain_openai.ChatOpenAI',Chat):asyncio.run(run())
    assert recorded[1]['response_format']['json_schema']['schema']==schema
    assert recorded[0]['max_retries']==0
