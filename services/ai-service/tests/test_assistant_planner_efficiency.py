"""Bounded routing, fresh subject-scoped evidence and accurate multi-step accounting."""
import json
from uuid import uuid4

import pytest

from app.core.config import Settings
from app.prompts.registry import PROMPTS
from app.services.assistant_planner import PlanValidator,parse_plan
from app.services.assistant_turn import planning_command
from app.services.errors import ExecutionError
from test_assistant_turn import Conversations,Grounded,pair,request


@pytest.mark.parametrize('act,message,reply',[
    ('GREETING','hello','Xin chào! Bạn muốn tìm hiểu nội dung gì của hiệp hội?'),
    ('ACK','Cảm ơn bạn','Rất vui được hỗ trợ bạn!'),
    ('CLOSE','Không cần thêm nữa','Tạm biệt bạn!'),
])
async def test_social_reply_has_no_context_replan_or_second_model_call(act,message,reply):
    raw=json.dumps({'mode':'ANSWER_DIRECTLY','act':act},ensure_ascii=False)
    service,grounded=Conversations(),Grounded([raw])
    result=await service._semantic_run(request(),'company',message,grounded,None,
        PROMPTS['assistant.grounded.v7'],'identity',0,[],None,None)
    assert result.content==reply and result.total_tokens==14
    assert result.input_tokens==10 and result.output_tokens==4
    assert len(grounded.execution.calls)==1 and not grounded.retriever.calls
    assert len(service.saved)==1 and service.saved[0][2]==reply


async def test_genuine_clarification_does_not_query_documents_or_account():
    service,grounded=Conversations(),Grounded([json.dumps({
        'mode':'ASK_CLARIFICATION'},ensure_ascii=False),'Bạn muốn hỏi về nội dung nào?'])
    result=await service._semantic_run(request(),'company','Cái đó?',grounded,None,
        PROMPTS['assistant.grounded.v7'],'identity',0,[],None,None)
    assert result.total_tokens==28 and len(grounded.execution.calls)==2
    assert not grounded.retriever.calls and result.content.endswith('?')


@pytest.mark.parametrize('value',[
    {'mode':'ANSWER_DIRECTLY','act':'CLOSE','reply':'Bạn có cần thêm gì không?'},
    {'mode':'ASK_CLARIFICATION','reply':'Tôi đã kiểm tra rồi.'},
    {'mode':'ANSWER_DIRECTLY','act':'GREETING','reply':'你好'},
    {'mode':'ANSWER_DIRECTLY','act':'CHAT','reply':'Phí là 350.000 đồng.'},
    {'mode':'GIVE_GENERAL_GUIDANCE','depends':'CURRENT_REQUEST','reply':'Không được bỏ qua bước viết có kiểm tra.'},
    {'mode':'SEARCH_ASSOCIATION_DOCUMENTS','query':'Điều lệ?','subject':'Điều lệ','reply':'Không được trả lời trước khi đọc tài liệu.'},
    {'mode':'ANSWER_DIRECTLY','act':'CHAT','reply':'x'*1001},
])
def test_planner_cannot_bypass_separate_output_generation(value):
    with pytest.raises(ExecutionError):
        PlanValidator(source_text=json.dumps({'state':{},'current_message':'Xin chào'})).validate(json.dumps(value,ensure_ascii=False))


def test_new_document_subject_and_clarification_do_not_expand_planning_prefix():
    settings=Settings(_env_file=None)
    rows=pair('Chương trình nào?','Chương trình thử nghiệm có nhiều thông tin.'*200)
    rows[0].citations=[{'title':'Chương trình mới','excerpt':'Nội dung có nguồn.'}]
    command,_,_,_=planning_command(request(),'Điều kiện chương trình Hội chợ Sao Mai là gì?',settings,rows)
    assert sum(len(m.content) for m in command.messages)<6000
    assert sum(len(m.content) for m in command.messages)<=settings.conversation_input_max_chars


async def test_document_generation_receives_resolved_question_not_earlier_wrong_dialogue():
    service=Conversations()
    grounded=Grounded([json.dumps({'mode':'SEARCH_ASSOCIATION_DOCUMENTS',
        'query':'Điều kiện chương trình Cầu nối xanh 2026?',
        'subject':'Cầu nối xanh 2026'},ensure_ascii=False),
        'Hồ sơ được phản hồi trong hai ngày làm việc.'])
    message='Điều kiện chương trình Cầu nối xanh 2026 là gì?'
    rows=pair('bai','OLD_WRONG_CLARIFICATION: Bạn cần cung cấp thêm thông tin.')
    await service._semantic_run(request(),'company',message,grounded,None,
        PROMPTS['assistant.grounded.v7'],'identity',2,rows,None,None)
    assert 'Cầu nối xanh 2026' in grounded.retriever.calls[0].query
    final='\n'.join(m.content for m in grounded.execution.calls[-1].messages)
    assert message in final and 'OLD_WRONG_CLARIFICATION' not in final


def test_decision_and_dialogue_remain_separate():
    assert parse_plan('{"mode":"ANSWER_DIRECTLY","act":"ACK"}').social_act == 'ACK'


async def test_a_clear_new_question_never_sends_the_old_pending_question_to_the_planner():
    message='Điều kiện chương trình Cầu nối xanh 2026 là gì?'
    grounded=Grounded([json.dumps({'mode':'SEARCH_ASSOCIATION_DOCUMENTS',
        'query':message,'subject':'Cầu nối xanh 2026'},ensure_ascii=False),
        'Hồ sơ được phản hồi trong hai ngày làm việc.'])
    await Conversations()._semantic_run(request(),'company',message,grounded,None,
        PROMPTS['assistant.grounded.v7'],'identity',2,
        pair('bai','OLD_PENDING_QUESTION: Bạn muốn hỏi về nội dung nào?'),None,None)
    assert len(grounded.execution.calls)==2
    first='\n'.join(m.content for m in grounded.execution.calls[0].messages)
    assert message in first and 'OLD_PENDING_QUESTION' not in first


def test_structural_article_heading_is_relevant_even_when_body_omits_the_question_words():
    from app.schemas.context import ContextHit
    from app.services.assistant_grounding import rank_passages
    from dataclasses import replace
    hit=ContextHit(uuid4(),uuid4(),uuid4(),'ASSOCIATION_DOCUMENT','tenant','allowed','1',
        'Quy chế năm 2026',0,'[Quy chế › Điều 1. Điều kiện tham gia]\nDoanh nghiệp phải được duyệt hồ sơ.','a'*64,.5)
    other=replace(hit,chunk_id=uuid4(),content='[Quy chế › Điều 2. Người tham dự]\nCầu nối xanh 2026 nhận tối đa 2 người.')
    assert rank_passages((other,hit),'Điều kiện tham gia Cầu nối xanh 2026?',1)==(hit,)


async def test_named_document_scope_preserves_every_access_filter_and_excludes_similar_demo():
    from contextlib import asynccontextmanager
    from types import SimpleNamespace as Row
    from app.schemas.context import RetrievalRequest
    from app.services.assistant_turn import _subject_scope
    tenant=uuid4()
    request=RetrievalRequest(tenant_id=tenant,query='Điều kiện?',source_types=('ASSOCIATION_DOCUMENT',),
        external_source_ids=('source',),association_document_ids=('original','other'))
    class Session:
        async def execute(self,statement):
            sql=str(statement)
            assert 'tenant_id' in sql and 'external_source_id IN' in sql and 'external_document_id IN' in sql
            assert 'is_active' in sql and 'expires_at' in sql
            return Row(all=lambda:[('older','[DEMO] Cầu nối xanh 2025'),
                ('original','[DEMO] Cầu nối xanh 2026'),('other','Hướng dẫn sự kiện mẫu 2026')])
    @asynccontextmanager
    async def sessions():yield Session()
    grounded=Row(execution=Row(database=Row(sessions=sessions)),settings=Settings(_env_file=None,
        AI_ASSOCIATION_DOCUMENT_SOURCE_TYPE='ASSOCIATION_DOCUMENT'))
    result=await _subject_scope(grounded,request,'Cầu nối xanh 2026')
    assert result.association_document_ids==('original',)
    assert result.tenant_id==tenant and result.external_source_ids==request.external_source_ids
    assert result.source_types==request.source_types and request.association_document_ids==('original','other')
    assert await _subject_scope(grounded,request,'hội viên') is request
    assert await _subject_scope(grounded,request,'Một chương trình hoàn toàn khác') is request
