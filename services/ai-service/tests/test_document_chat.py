"""Document chat decisions never supply authority or fabricate full-document coverage."""
import json
from types import SimpleNamespace

import pytest

from app.core.errors import ExecutionError
from app.features.assistant.assistant_planner import PlanValidator, TurnPlan, parse_plan
from app.features.assistant.assistant_documents import document_first_plan, selected_documents, SummaryValidator
from app.features.execution.output_validation import evidence_numbers


def state(message, documents=()):
    return json.dumps({'current_message': message, 'state': {'documents': list(documents)}}, ensure_ascii=False)


@pytest.mark.parametrize('question', [
    'tên đề tài trong tài liệu là gì', 'phương pháp nghiên cứu được mô tả thế nào',
    'tai lieu nay trinh bay cong nghe gi', 'giải thích kiến trúc trong báo cáo',
])
def test_document_request_can_search_even_when_classifier_rejects_topic(question):
    request = SimpleNamespace(association_document_ids=('allowed',))
    plan = document_first_plan(TurnPlan('OUT_OF_SCOPE'), request, question)
    assert plan.mode == 'SEARCH_ASSOCIATION_DOCUMENTS' and plan.queries == (question,)


def test_probe_does_not_authorize_private_tools_or_change_legacy_callers():
    account = TurnPlan('READ_MY_ACCOUNT', account_field='PACKAGE')
    assert document_first_plan(account, SimpleNamespace(association_document_ids=()), 'gói của tôi') is account
    outside = TurnPlan('OUT_OF_SCOPE')
    assert document_first_plan(outside, SimpleNamespace(association_document_ids=None), 'weather') is outside


def test_typed_summary_and_document_selection_are_validated_against_server_catalog():
    text = state('Tóm tắt tài liệu', [{'index': 1, 'title': 'Báo cáo kiến trúc', 'document_id': 'allowed'}])
    raw = json.dumps({'mode': 'SEARCH_ASSOCIATION_DOCUMENTS', 'query': 'Tóm tắt tài liệu',
        'subject': 'tài liệu', 'operation': 'SUMMARIZE_DOCUMENT', 'document_index': 1})
    plan = parse_plan(PlanValidator(frozenset(evidence_numbers(text)), text).validate(raw))
    assert plan.operation == 'SUMMARIZE_DOCUMENT'
    assert selected_documents(plan, json.loads(text)['state']['documents']) == ('allowed',)
    with pytest.raises(ExecutionError):
        PlanValidator(frozenset(), text).validate(raw.replace('"document_index": 1', '"document_index": 2'))


def test_summary_does_not_silently_choose_latest_of_multiple_documents():
    docs = [{'index': 1, 'document_id': 'a'}, {'index': 2, 'document_id': 'b'}]
    assert selected_documents(TurnPlan('SEARCH_ASSOCIATION_DOCUMENTS', operation='SUMMARIZE_DOCUMENT'), docs) is None
    assert selected_documents(TurnPlan('SEARCH_ASSOCIATION_DOCUMENTS'), docs[:1]) == ('a',)


def test_document_picker_requires_an_explicit_title_or_a_response_to_our_picker():
    from app.features.assistant.assistant_documents import explicit_document_choice
    docs=[{'index':1,'document_id':'a','title':'Báo cáo xanh'},
        {'index':2,'document_id':'b','title':'Quy chế hội viên'}]
    assert explicit_document_choice(state('Tóm tắt tài liệu này',docs),docs) is None
    assert explicit_document_choice(state('Tóm tắt Quy chế hội viên',docs),docs)==('b',)
    assert explicit_document_choice(state('2',docs),docs) is None
    pending=json.loads(state('2',docs))
    pending['state']['pending_question']='Bạn muốn tóm tắt tài liệu nào? Vui lòng chọn tên tài liệu:\n1. Báo cáo xanh\n2. Quy chế hội viên'
    assert explicit_document_choice(json.dumps(pending),docs)==('b',)


def test_partial_summary_is_labelled_after_evidence_validation():
    class Guard:
        failure_code = 'guard'
        def validate(self, value):
            assert value == 'Nội dung đã kiểm chứng.'
            return value
    result = SummaryValidator(Guard(), partial=True).validate('Nội dung đã kiểm chứng.')
    assert 'chưa phải toàn bộ' in result and result.endswith('Nội dung đã kiểm chứng.')
    assert SummaryValidator(Guard(), partial=False).validate('Nội dung đã kiểm chứng.') == 'Nội dung đã kiểm chứng.'


def test_document_operation_uses_configured_budget_without_short_question_discount():
    from app.features.assistant.assistant_evidence import output_token_limit
    settings=SimpleNamespace(assistant_max_output_tokens=384,assistant_summary_max_output_tokens=768,
        assistant_answer_style='STANDARD')
    assert output_token_limit('Công nghệ nào?',settings,operation='ANSWER')==384
    assert output_token_limit('Giải thích phần đó',settings,operation='EXPLAIN')==768
    assert output_token_limit('Phí bao nhiêu?',settings)==192


@pytest.mark.parametrize('suffix',[' 2.','\n3.','\n4)'])
def test_token_boundary_does_not_leave_an_empty_list_item(suffix):
    from app.features.execution.service import last_complete_sentence
    complete='Nội dung đã đọc có cơ chế truy hồi tài liệu và kiểm tra nguồn trước khi trả lời.'
    assert last_complete_sentence(complete+suffix)==complete
    numeric='Số lượng doanh nghiệp được đăng ký tối đa cho hoạt động này là 2.'
    assert last_complete_sentence(numeric)==numeric


def test_historical_document_cannot_restore_revoked_source_or_choose_replacement():
    from app.features.assistant.assistant_documents import reference_documents
    old=json.dumps({'state':{'grounded_reference':{'document_ids':['revoked']}}})
    assert reference_documents(old,[{'index':1,'document_id':'replacement'}]) == ()
    assert reference_documents(old,[{'index':1,'document_id':'revoked'}]) == ('revoked',)


def test_document_identity_is_reserved_inside_the_history_budget():
    from uuid import uuid4
    from app.features.assistant.assistant_turn import grounded_reference
    execution=uuid4()
    citation={'external_document_id':'allowed','source_version':'1','title':'Báo cáo kiến trúc nền tảng',
        'excerpt':('Nội dung được kiểm chứng trong tài liệu. '*15)}
    history=[SimpleNamespace(role='ASSISTANT',execution_id=execution,citations=[citation],
        content='Mục tiêu chính là xây dựng nền tảng hỗ trợ kết nối doanh nghiệp. '*8),
        SimpleNamespace(role='USER',execution_id=execution,content='Mục tiêu chính là gì?')]
    reference=grounded_reference(history,1200)
    assert reference['document_ids']==['allowed']
    assert len(json.dumps(reference,ensure_ascii=False))<=1200
    assert grounded_reference(history,0) is None


def test_document_identifiers_cannot_mix_numbers_from_different_source_tokens():
    from app.features.execution.output_validation import EvidenceBoundOutputValidator
    from app.core.errors import ErrorCode
    class Inner:
        failure_code=ErrorCode.ASSISTANT_INVALID_RESPONSE
        def validate(self,value):return value
    validator=EvidenceBoundOutputValidator(Inner(),1,'REPORT021_AI_PLATFORM, tác giả author23')
    with pytest.raises(ExecutionError):validator.validate('Tài liệu REPORT023_AI_PLATFORM mô tả nền tảng.')


@pytest.mark.parametrize('question,label,noise', [
    ('Tên đề tài trong tài liệu là gì?', 'Tên dự án: Nền tảng kết nối xanh.',
     'Hướng dẫn viết tên miền và các tài liệu kỹ thuật.'),
    ('Tác giả của tài liệu là ai?', 'Tác giả: Nguyễn An.',
     'Các tài liệu này được tác giả tham khảo để viết báo cáo.'),
])
def test_requested_inline_field_precedes_incidental_mentions(question,label,noise):
    from uuid import uuid4
    from app.features.assistant.assistant_grounding import rank_passages
    from app.features.knowledge.schemas import ContextHit
    def hit(content):
        return ContextHit(uuid4(),uuid4(),uuid4(),'ASSOCIATION_DOCUMENT','source','allowed','1',
            'Report.docx',0,'[Report.docx › Nội dung]\n'+content,'a'*64,1.)
    expected=hit(label)
    assert rank_passages((hit(noise),expected),question,1)==(expected,)


def test_document_tools_keep_sql_access_filters_and_reading_order():
    import asyncio
    from contextlib import asynccontextmanager
    from uuid import uuid4
    from sqlalchemy.dialects import postgresql
    from app.core.config import Settings
    from app.features.assistant.assistant_documents import document_catalog,read_document
    from app.features.advisory.schemas import AssistantRequest
    from app.features.knowledge.schemas import ContextHit
    tenant=uuid4(); statements=[]
    hit=ContextHit(uuid4(),uuid4(),uuid4(),'ASSOCIATION_DOCUMENT','source','allowed','1','Report',0,'Actual text','a'*64,0)
    class Result:
        def all(self):return [('allowed','Report','1')]
        def mappings(self):return SimpleNamespace(all=lambda:[hit.__dict__])
    class Session:
        async def execute(self,statement):statements.append(statement);return Result()
        async def scalar(self,statement):statements.append(statement);return 8
    @asynccontextmanager
    async def sessions():yield Session()
    grounded=SimpleNamespace(settings=Settings(AI_ASSOCIATION_DOCUMENT_SOURCE_TYPE='ASSOCIATION_DOCUMENT'),
        execution=SimpleNamespace(database=SimpleNamespace(sessions=sessions)))
    request=AssistantRequest(tenant_id=tenant,correlation_id='test',retrieval_query='summary',user_message='summary',
        source_types=('ASSOCIATION_DOCUMENT',),association_document_ids=('allowed',),top_k=2)
    async def run():
        assert (await document_catalog(grounded,request))[0]['document_id']=='allowed'
        hits,total=await read_document(grounded,request)
        assert hits==(hit,) and total==8
    asyncio.run(run())
    for statement in statements:
        compiled=statement.compile(dialect=postgresql.dialect());sql=str(compiled)
        assert 'tenant_id =' in sql and 'expires_at' in sql and 'is_active IS true' in sql
        assert 'external_document_id IN' in sql and tenant in compiled.params.values()
        assert any('allowed' in value for value in compiled.params.values() if isinstance(value,(list,tuple)))
    assert 'ai_context_chunks.chunk_index' in str(statements[-1].compile())


@pytest.mark.parametrize('operation,ambiguous,contextual', [('ANSWER',False,False),('EXPLAIN',False,False),
    ('SUMMARIZE_DOCUMENT',False,False),('SUMMARIZE_DOCUMENT',True,False),('ANSWER',False,True)])
def test_conversation_executes_document_tool_and_preserves_citations(operation,ambiguous,contextual):
    import asyncio
    from contextlib import asynccontextmanager
    from unittest.mock import AsyncMock,patch
    from uuid import uuid4
    from app.core.config import Settings
    from app.features.advisory.schemas import AssistantRequest
    from app.features.assistant.conversations import ConversationService
    from app.features.execution.grounded_execution import GroundedExecutionService
    from app.features.execution.schemas import ExecutionResult
    from app.features.knowledge.schemas import ContextHit
    from app.prompts.registry import PROMPTS
    settings=SimpleNamespace(**Settings().model_dump())
    settings.association_document_source_type='ASSOCIATION_DOCUMENT'
    settings.conversation_history_max_chars=4000
    settings.conversation_message_max_chars=4000
    hit=ContextHit(uuid4(),uuid4(),uuid4(),'ASSOCIATION_DOCUMENT','source','allowed','1','Report',0,'Nội dung được kiểm chứng.','a'*64,1.)
    statements=[]
    class Result:
        def all(self):return [('allowed','Report','1'),('other','Other report','1')] if ambiguous else [('allowed','Report','1')]
        def mappings(self):return SimpleNamespace(all=lambda:[hit.__dict__])
    class Session:
        async def execute(self,stmt):statements.append(stmt);return Result()
        async def scalar(self,stmt):statements.append(stmt);return 3
    @asynccontextmanager
    async def sessions():yield Session()
    database=SimpleNamespace(sessions=sessions)
    execution=SimpleNamespace(database=database,execute=AsyncMock(return_value=ExecutionResult(uuid4(),'SUCCEEDED',None,None,content='Nội dung được kiểm chứng.')))
    grounded=GroundedExecutionService(SimpleNamespace(retrieve=AsyncMock(return_value=(hit,))),execution,settings)
    service=ConversationService(database,settings)
    service._source_target=AsyncMock(return_value=('OTHER',ExecutionResult(None,'SUCCEEDED',None,None)))
    service._translate_queries=AsyncMock(side_effect=lambda request,queries,*args:(queries,ExecutionResult(None,'SUCCEEDED',None,None)))
    plan=(TurnPlan('OUT_OF_SCOPE') if operation=='ANSWER' else
        TurnPlan('SEARCH_ASSOCIATION_DOCUMENTS',('giải thích tài liệu',),subject='tài liệu',operation=operation,document_index=1))
    service._understand=AsyncMock(return_value=(plan,ExecutionResult(uuid4(),'SUCCEEDED',None,None)))
    service._cache_answer=AsyncMock()
    service.reuse=AsyncMock(return_value=ExecutionResult(uuid4(),'SUCCEEDED',None,None,content='Chọn tài liệu'))
    history=[]
    cache=None
    if contextual:
        old=uuid4()
        history=[SimpleNamespace(role='ASSISTANT',execution_id=old,content='Xin chào, tôi là trợ lý.',citations=(),turn_kind=''),
            SimpleNamespace(role='USER',execution_id=old,content='Xin chào')]
        cache=SimpleNamespace(fingerprint=AsyncMock(return_value='key'),load=AsyncMock(return_value=None))
    request=AssistantRequest(tenant_id=uuid4(),correlation_id='regression',retrieval_query='giải thích tài liệu',
        user_message='giải thích tài liệu',association_document_ids=('allowed','other') if ambiguous else ('allowed',),
        source_types=('ASSOCIATION_DOCUMENT',),top_k=2)
    async def run():
        with patch('app.features.assistant.conversations.retrieve_for_plan',AsyncMock(return_value=(hit,))) as retrieve:
            result=await service._semantic_run(request,'company',request.user_message,grounded,None,
                PROMPTS['assistant.grounded.v9'],'fingerprint',0,history,cache,'key' if contextual else None)
            if ambiguous:
                assert result.citations==() and not execution.execute.await_count
                assert 'Bạn muốn tóm tắt tài liệu nào?' in service.reuse.await_args.args[5].content
                return
            assert result.status=='SUCCEEDED' and result.citations[0].external_document_id=='allowed'
            if contextual:
                assert service._cache_answer.await_args.args[1] is None
                cache.load.assert_not_awaited()
            call=execution.execute.call_args
            validator=call.kwargs['validator']
            value=validator.validate('Nội dung được kiểm chứng.')
            assert ('chưa phải toàn bộ' in value)==(operation=='SUMMARIZE_DOCUMENT')
            assert call.args[0].capability=='assistant.grounded'
            if operation!='SUMMARIZE_DOCUMENT':
                assert retrieve.await_args.args[1].association_document_ids==('allowed',)
    asyncio.run(run())
