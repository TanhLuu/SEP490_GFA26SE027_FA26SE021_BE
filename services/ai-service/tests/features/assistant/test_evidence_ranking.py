"""Relevant evidence from every query competes within the same authorized chunk budget."""
from hashlib import sha256
from types import SimpleNamespace
from unittest.mock import AsyncMock
from uuid import uuid4

from app.core.config import Settings
from app.features.assistant.document_reading import collect_hits
from app.features.knowledge.schemas import ContextHit, GroundedExecutionRequest


def hit(text,index,document):
    return ContextHit(uuid4(),document,uuid4(),'ASSOCIATION_DOCUMENT','tenant-source','allowed','1',
        'Quy chế hội viên',index,text,sha256(text.encode()).hexdigest(),.02)


async def test_original_question_evidence_is_not_crowded_out_by_a_rewrite():
    document=uuid4()
    noise=[hit(f'Thông tin chung về hoạt động hội viên số {i}.',i,document) for i in range(3)]
    relevant=hit('[Quy chế › Điều kiện hoàn phí]\nKhông được hoàn phí nếu hủy sau hạn đăng ký.',4,document)
    queries=['Hoạt động hội viên','Trường hợp nào không được hoàn phí?']
    retriever=SimpleNamespace(retrieve=AsyncMock(side_effect=[tuple(noise),(relevant,)]))
    settings=Settings(_env_file=None,AI_ENVIRONMENT='Test',AI_DOCUMENT_READ_MAX_CHUNKS=2)
    grounded=SimpleNamespace(settings=settings,retriever=retriever)
    command=GroundedExecutionRequest(tenant_id=uuid4(),capability='assistant.grounded',correlation_id='rank',
        retrieval_query=queries[0],source_types=('ASSOCIATION_DOCUMENT',),association_document_ids=('allowed',),
        messages=({'role':'user','content':queries[1]},))
    actual,total=await collect_hits(grounded,command,queries,False,question=queries[1])
    assert actual[0].chunk_id==relevant.chunk_id
    assert len(actual)==2 and total==4
    assert all(call.args[0].association_document_ids==('allowed',) for call in retriever.retrieve.await_args_list)


async def test_duplicate_search_hints_are_deduplicated_and_query_count_is_bounded():
    retriever=SimpleNamespace(retrieve=AsyncMock(return_value=()))
    grounded=SimpleNamespace(settings=Settings(_env_file=None,AI_ENVIRONMENT='Test'),retriever=retriever)
    command=GroundedExecutionRequest(tenant_id=uuid4(),capability='assistant.grounded',correlation_id='bound',
        retrieval_query='one',messages=({'role':'user','content':'question'},))
    assert await collect_hits(grounded,command,['one','one','two','three','four'],False)==((),0)
    assert [call.args[0].query for call in retriever.retrieve.await_args_list]==['one','two','three']
