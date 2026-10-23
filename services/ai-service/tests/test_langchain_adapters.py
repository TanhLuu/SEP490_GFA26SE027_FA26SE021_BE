"""LangChain adapters (I2): same section structure and transport contract as the native pipeline."""
from uuid import uuid4
import pytest
from usage_policy_helpers import PolicySettings as Settings
from app.schemas.execution import Message
from app.services.context_chunker import chunk_structured
from app.services.errors import ErrorCode, ExecutionError
from app.services.langchain_adapters import LangChainOpenAiTransport, chunk_structured_langchain
from app.services.model_selector import SelectedModel
from controlled_provider import controlled_provider
DOCUMENT = '\n'.join(['Chương I. QUY ĐỊNH CHUNG', 'Điều 1. Phạm vi', 'Quy chế áp dụng cho hội viên doanh nghiệp. ' * 40, 'Điều 2. Phí hội viên', 'Phí hội viên hằng năm là 1.200.000 đồng; đóng trước ngày 31/3.'])

def settings(**values):
    return Settings(_env_file=None, AI_ENVIRONMENT='Test', AI_CONTEXT_CHUNK_SIZE_CHARS='600', AI_CONTEXT_CHUNK_OVERLAP_CHARS='80', **values)

def test_langchain_splitter_keeps_sections_and_their_path_prefix():
    native = chunk_structured(DOCUMENT, 'Quy chế hội viên', settings())
    langchain = chunk_structured_langchain(DOCUMENT, 'Quy chế hội viên', settings())
    assert langchain and all((bool(chunk.content) for chunk in langchain))
    assert all((chunk.content.startswith('[Quy chế hội viên › Chương I. QUY ĐỊNH CHUNG › Điều ') for chunk in langchain))
    assert not any(('Điều 1' in chunk.content and 'Điều 2' in chunk.content for chunk in langchain))
    assert max((len(chunk.content) for chunk in langchain)) <= 600
    fee = [c.content for c in langchain if 'Điều 2' in c.content]
    assert fee == [c.content for c in native if 'Điều 2' in c.content]
    assert chunk_structured(DOCUMENT, 'Quy chế hội viên', settings(AI_CONTEXT_SPLITTER='langchain')) == langchain

def selection(base_url):
    return SelectedModel(uuid4(), uuid4(), 'controlled-model', base_url, 128)

async def test_langchain_chat_completes_with_safe_errors():
    with controlled_provider('Câu trả lời có căn cứ.', 'SENSITIVE-PROVIDER-TEXT') as provider:
        transport = LangChainOpenAiTransport(settings())
        completion = await transport.complete(selection(provider.base_url), (Message(role='system', content='Hệ thống'), Message(role='user', content='Phí hội viên?')))
        assert completion.content == 'Câu trả lời có căn cứ.'
        sent = provider.calls[-1]
        assert sent['path'] == '/v1/chat/completions' and sent['payload']['max_tokens'] == 128
        assert [m['role'] for m in sent['payload']['messages']] == ['system', 'user']
        provider.mode = 'reject'
        with pytest.raises(ExecutionError) as rejected:
            await transport.complete(selection(provider.base_url), (Message(role='user', content='x'),))
        assert rejected.value.code == ErrorCode.REJECTED and 'SENSITIVE' not in str(rejected.value)

def test_chat_engine_is_selected_by_configuration_only():
    from app.db.session import Database
    from app.services.execution_service import create_execution_service
    assert type(create_execution_service(Database(None),settings()).transport).__name__ == 'OpenAiCompatibleTransport'
    assert isinstance(create_execution_service(Database(None),settings(AI_CHAT_ENGINE='langchain')).transport, LangChainOpenAiTransport)
