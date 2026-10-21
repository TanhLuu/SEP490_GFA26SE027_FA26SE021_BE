"""Unified planning, fresh evidence, account isolation and finite conversation memory."""
import json
from types import SimpleNamespace as Row
from uuid import uuid4
import pytest
from app.core.config import Settings
from app.schemas.advisory import AssistantRequest
from app.schemas.context import ContextHit, GroundedExecutionRequest
from app.schemas.execution import ExecutionResult, Message
from app.services.assistant_turn import (combined_usage, compact_history, JsonTextValidator,
    text_schema, planning_command, planning_key, retrieve_for_plan)
from app.services.assistant_planner import PLAN_PROMPT, PLAN_SCHEMA, PlanValidator, parse_plan
from app.services.assistant_reply import reply_prompt, reply_messages
from app.services.conversations import ConversationService
from app.services.errors import ExecutionError, ErrorCode
from app.services.output_validation import AssistantOutputValidator, EvidenceBoundOutputValidator
from app.services.temporal_evidence import complete_calendar_sentences
from app.prompts.registry import PROMPTS

def pair(user, assistant):
    execution = uuid4()
    return [Row(role='ASSISTANT', content=assistant, execution_id=execution),
            Row(role='USER', content=user, execution_id=execution)]

def request(**updates):
    return AssistantRequest(tenant_id=uuid4(), conversation_id=uuid4(), external_actor_id='owner',
        correlation_id='semantic-unit', idempotency_key='key', source_types=('ASSOCIATION_DOCUMENT',),
        association_document_ids=('document',), retrieval_query='question', user_message='Cái sau', **updates)

EVIDENCE = 'Sự kiện nhận đăng ký từ 08:00 ngày 21/10/2026 đến 17:00 ngày 28/10/2026.'

class Execution:
    def __init__(self, outputs): self.outputs, self.calls, self.options = list(outputs), [], []
    async def execute(self, command, **kwargs):
        self.calls.append(command); self.options.append(kwargs)
        raw = self.outputs.pop(0)
        if 'text' in (kwargs.get('response_schema') or {}).get('properties', {}):
            raw = json.dumps({'text': raw}, ensure_ascii=False)
        content = kwargs['validator'].validate(raw)
        identity = uuid4()
        if kwargs.get('success_writer'): await kwargs['success_writer'](None, identity, content)
        return ExecutionResult(identity, 'SUCCEEDED', uuid4(), uuid4(), content=content,
                               input_tokens=10, output_tokens=4, total_tokens=14)

class Retriever:
    def __init__(self): self.calls = []
    async def retrieve(self, command):
        self.calls.append(command)
        return (ContextHit(uuid4(), uuid4(), uuid4(), 'ASSOCIATION_DOCUMENT', str(command.tenant_id),
            'document', 'v1', 'Tài liệu', 0, 'Hồ sơ được phản hồi trong hai ngày làm việc.', '0'*64, 1.),)

class Grounded:
    def __init__(self, outputs):
        self.execution, self.retriever = Execution(outputs), Retriever()
        self.settings = Settings(_env_file=None)
    async def prepare(self, command, prompt, evidence_hits):
        return command, Row(citations=(), context_fingerprint='fingerprint', retrieved_chunk_count=len(evidence_hits),
            evidence_text=evidence_hits[0].content, evidence_passages=evidence_hits)

class Conversations(ConversationService):
    def __init__(self):
        super().__init__(None, Settings(_env_file=None)); self.saved = []
    async def _persist_pair(self, session, request, subject, message, count, identity, content, citations=(), *, topic=None):
        self.saved.append((request.external_actor_id, message, content, citations))
    async def reuse(self, request, subject, message, prompt, fingerprint, cached, **kwargs):
        identity = uuid4()
        await self._persist_pair(None,request,subject,message,0,identity,cached.content)
        return ExecutionResult(identity,'SUCCEEDED',None,None,content=cached.content,input_tokens=0,output_tokens=0,total_tokens=0)

def plan(mode, question=None):
    value={'mode':mode}
    if mode=='SEARCH_ASSOCIATION_DOCUMENTS':
        value['query']=question
        value['subject']='gói Kết nối' if 'gói Kết nối' in question else 'gia hạn'
    if mode=='READ_MY_ACCOUNT':value['field']=question
    if mode=='ANSWER_DIRECTLY':value['act']=question or 'HELP'
    return json.dumps(value,ensure_ascii=False)


def test_compact_context_keeps_roles_and_subject_after_long_answer():
    rows = pair('Phí gói Kết nối bao nhiêu?', 'Thông tin dài. ' * 450)
    selected = compact_history(rows, 4000)
    assert [m.role for m in selected] == ['user', 'assistant']
    assert selected[0].content == rows[1].content
    assert 'đã rút gọn' in selected[1].content
    assert sum(len(m.content) for m in selected) <= 4000
    assert compact_history(rows, 0) == ()
    assert compact_history(rows[:1], 4000) == ()



def test_pending_choices_and_earlier_subject_reach_understanding_without_keyword_gate():
    rows = pair('Phí?', 'Bạn muốn đăng ký mới hay gia hạn?') + pair('Phí gói Kết nối?', 'Bạn muốn tra cứu gì thêm?')
    rows[0].turn_kind='dialogue-clarify-v6'
    command, count, selected, state = planning_command(request(), 'Cái sau', Settings(_env_file=None), rows)
    assert count == 4
    assert command.capability == 'assistant.understanding'
    assert json.loads(command.messages[-1].content)['current_message'] == 'Cái sau'
    assert 'gia hạn' in '\n'.join(m.content for m in command.messages)
    assert 'Kết nối' in '\n'.join(m.content for m in command.messages)
    assert command.idempotency_key != 'key'
    changed = request().model_copy(update={'external_actor_id': 'other'})
    assert planning_key(changed) != planning_key(request())



@pytest.mark.parametrize('text', [
    'Đăng ký bắt đầu lúc 08:00 ngày 28/10/2026.',
    'Đăng ký từ 17:00 ngày 21/10/2026 đến 08:00 ngày 28/10/2026.',
    'Đăng ký bắt đầu lúc 17:00 ngày 28/10/2026.',
    'Hạn là 17:00 ngày 28/10/2026. Đăng ký bắt đầu 08:00 cùng ngày.',
    'Đăng ký bắt đầu ngày 28/10/2026.',
])
def test_wrong_calendar_bindings_are_rejected_even_when_all_numbers_exist(text):
    with pytest.raises(ExecutionError):
        EvidenceBoundOutputValidator(AssistantOutputValidator(2000), 1, EVIDENCE).validate(text)



@pytest.mark.parametrize('text', [
    'Hạn đăng ký là 17:00 ngày 28/10/2026.',
    'Đăng ký từ 08:00 ngày 21/10/2026 đến 17:00 ngày 28/10/2026.',
    'Hạn đăng ký là ngày 28/10/2026.',
    'Đăng ký bắt đầu ngày 21/10/2026.',
    'Đăng ký từ 08:00 ngày 2026-10-21 đến 17:00 ngày 2026-10-28.',
])
def test_valid_calendar_bindings_and_iso_equivalents_remain_usable(text):
    assert EvidenceBoundOutputValidator(AssistantOutputValidator(2000), 1, EVIDENCE).validate(text) == text



def test_dialogue_state_uses_execution_metadata_not_old_factual_prose():
    rows = pair('Gói của tôi đang dùng?', 'Thông tin của chính tài khoản.')
    rows[0].turn_kind = 'dialogue-account-v2'
    _, _, _, state = planning_command(request(), 'Còn hạn?', Settings(_env_file=None), rows)
    assert json.loads(state)['state']['last_answer_source'] == 'ACCOUNT'
    _, _, _, state = planning_command(request(), 'Còn hạn?', Settings(_env_file=None), [])
    assert 'last_answer_source' not in json.loads(state)['state']


def test_older_account_answers_stay_out_of_clarification_generation():
    rows = pair('Chào bạn', 'Xin chào!') + pair('Gói của tôi?', 'Gói riêng nhạy cảm 999')
    rows[2].turn_kind = 'dialogue-account-v2'
    messages = reply_messages(rows, 'Quy trình như nào?', 'ASK_CLARIFICATION', Settings(_env_file=None))
    text = '\n'.join(m.content for m in messages)
    assert 'Gói riêng nhạy cảm 999' not in text
    assert 'Quy trình như nào?' in text


def test_internal_answer_dto_preserves_aggregate_usage_for_company():
    from app.api.routes.integration import answer_payload
    value = ExecutionResult(uuid4(), 'SUCCEEDED', None, None, content='Xin chào!',
        input_tokens=12, output_tokens=8, total_tokens=20)
    payload = answer_payload(Row(conversation_id=uuid4()), value)
    assert (payload['input_tokens'], payload['output_tokens'], payload['total_tokens']) == (12, 8, 20)
    assert 'output_repaired' not in payload



@pytest.mark.parametrize('questions,required,value', [(False,False,'Bạn cần gì nữa?'), (True,True,'Chưa rõ nội dung.'), (True,False,'你好')])
def test_json_text_and_dialogue_constraints_also_apply_if_provider_ignores_schema(questions,required,value):
    with pytest.raises(ExecutionError):
        JsonTextValidator(AssistantOutputValidator(1000),questions,required).validate(json.dumps({'text':value}))



def test_provider_schema_keeps_grammar_simple_while_decoded_text_is_validated():
    assert text_schema(1000)['properties']['text'] == {'type':'string'}
    assert JsonTextValidator(AssistantOutputValidator(1000),questions=False).validate(
        json.dumps({'text':'Hẹn gặp lại bạn!'})) == 'Hẹn gặp lại bạn!'



def test_clock_completion_copies_only_a_unique_whole_source_sentence():
    answer='Hạn đăng ký ngày 28/10/2026.'
    assert complete_calendar_sentences(answer,EVIDENCE) == EVIDENCE
    conflicting=EVIDENCE+'\nSự kiện khác nhận đăng ký đến 12:00 ngày 28/10/2026.'
    assert complete_calendar_sentences(answer,conflicting) == answer
    precise='Hạn đăng ký là 17:00 ngày 28/10/2026.'
    assert complete_calendar_sentences(precise,EVIDENCE) == precise



def test_zero_history_budget_removes_subject_and_choices_from_state():
    settings=Settings(_env_file=None,AI_ASSISTANT_HISTORY_MAX_CHARS=0)
    # Use the live field name directly so this test is independent of env alias defaults.
    settings=settings.model_copy(update={'assistant_history_max_chars':0})
    _,count,selected,state=planning_command(request(),'Cái sau',settings,
        pair('Phí gói Kết nối?','Bạn chọn đăng ký mới hay gia hạn?'))
    assert count == 0 and selected == ()
    assert json.loads(state)['state'] == {'recent_user_requests':[], 'pending_question':None,
        'offered_choices':[], 'topic_hint':None}



@pytest.mark.parametrize('text',['Tôi giúp bạn tìm hiểu какую тему?', 'Tôi hỗ trợ bạn với こんにちは.',
    'Tôi giúp tra cứu tài liệu 한국어.'])
def test_mixed_scripts_are_rejected_even_in_vietnamese_prose(text):
    with pytest.raises(ExecutionError):
        AssistantOutputValidator(1000).validate(text)



def test_dialogue_grammar_allows_vietnamese_but_not_cyrillic():
    import re
    pattern=text_schema(1000,dialogue=True)['properties']['text']['pattern']
    assert re.fullmatch(pattern,'Tôi giúp tra cứu tài liệu hiệp hội. Bạn muốn tìm hiểu gì?')
    assert not re.fullmatch(pattern,'Bạn muốn biết về какую тему?')



@pytest.mark.parametrize('raw,reason', [
    ('{"text":"private-do-not-log","text":"khác"}','TEXT_JSON_CONTRACT'),
    ('{"text":"private-do-not-log 你好"}','LANGUAGE_OR_INTERNAL_MARKER'),
])
def test_rejection_logs_safe_category_without_model_text(caplog,raw,reason):
    with pytest.raises(ExecutionError):
        JsonTextValidator(AssistantOutputValidator(1000)).validate(raw)
    assert reason in caplog.text and 'private-do-not-log' not in caplog.text



@pytest.mark.parametrize('limit', [1, 3, 5])
async def test_multi_query_evidence_obeys_total_caller_limit_and_preserves_both_tasks(limit):
    tenant = uuid4()
    def hit(index):
        return ContextHit(uuid4(), uuid4(), uuid4(), 'ASSOCIATION_DOCUMENT', str(tenant),
            str(uuid4()), '1', 'Rules', index, f'Approved passage {index}', 'a'*64, 1.)
    first, second = tuple(hit(i) for i in range(6)), tuple(hit(i+6) for i in range(6))
    calls = []
    class Search:
        async def retrieve(self, command):
            calls.append(command)
            return first if command.query == 'first task' else second
    grounded = Row(settings=Settings(_env_file=None, AI_ASSOCIATION_DOCUMENT_SOURCE_TYPE='ASSOCIATION_DOCUMENT'), retriever=Search())
    command = GroundedExecutionRequest(tenant_id=tenant, capability='assistant.grounded', correlation_id='cap',
        retrieval_query='task', top_k=limit, source_types=('ASSOCIATION_DOCUMENT',), association_document_ids=('allowed',),
        messages=(Message(role='user', content='task'),))
    hits = await retrieve_for_plan(grounded, command, ('first task', 'second task'))
    assert len(hits) == limit and hits[0] == first[0]
    if limit > 1:
        assert hits[1] == second[0]
    assert all(c.top_k == limit and c.association_document_ids == command.association_document_ids
               and c.tenant_id == tenant for c in calls)



async def test_neighbor_before_match_never_displaces_primary_evidence_under_small_cap():
    from contextlib import asynccontextmanager
    from dataclasses import asdict
    tenant, document = uuid4(), uuid4()
    def hit(index):
        return ContextHit(uuid4(), document, uuid4(), 'ASSOCIATION_DOCUMENT', str(tenant),
            'allowed', '1', 'Rules', index, f'[Rules › Article 1]\nPassage {index}', 'a'*64, 1.)
    primary, before, after = hit(1), hit(0), hit(2)
    class Search:
        async def retrieve(self, command): return (primary,)
    class Session:
        async def execute(self, statement):
            # Neighbor reads still use the tenant/document-filtered SQL path.
            sql = str(statement)
            assert 'tenant_id' in sql and 'external_document_id IN' in sql
            return Row(mappings=lambda: Row(all=lambda: [asdict(before), asdict(after)]))
    @asynccontextmanager
    async def sessions(): yield Session()
    grounded = Row(settings=Settings(_env_file=None, AI_ASSOCIATION_DOCUMENT_SOURCE_TYPE='ASSOCIATION_DOCUMENT'), retriever=Search(),
                   execution=Row(database=Row(sessions=sessions)))
    for limit in (1, 2):
        command = GroundedExecutionRequest(tenant_id=tenant, capability='assistant.grounded', correlation_id='cap',
            retrieval_query='task', top_k=limit, source_types=('ASSOCIATION_DOCUMENT',), association_document_ids=('allowed',),
            messages=(Message(role='user', content='task'),))
        hits = await retrieve_for_plan(grounded, command, ('task',))
        assert len(hits) == limit and primary in hits
        if limit == 2:
            assert hits == (before, primary)



def test_unknown_invoice_is_not_inferred_from_active_membership():
    from app.schemas.assistant_account import AssistantAccountContext
    from app.db.base import utc_now
    context = AssistantAccountContext(tenant_id=uuid4(), external_actor_id='owner', company_id=uuid4(),
        observed_at=utc_now(), membership_status='ACTIVE')
    from app.services.assistant_account import account_response
    text, missing = account_response(context,'FEE')
    assert missing and 'chưa kiểm tra' in text.casefold()
    assert 'đã thanh toán' not in text


@pytest.mark.parametrize('raw', ['{}', '{"mode":"PAY","question":null}',
    '{"mode":"ANSWER_DIRECTLY","question":"Hội phí?"}',
    '{"mode":"SEARCH_ASSOCIATION_DOCUMENTS","question":null}',
    '{"mode":"ANSWER_DIRECTLY","mode":"READ_MY_ACCOUNT","question":null}',
    '{"mode":"ANSWER_DIRECTLY","question":null,"text":"secret"}',
    '{"mode":true,"question":null}'])
def test_invalid_plans_fail_closed_without_inventing_a_task(raw):
    with pytest.raises(ExecutionError): PlanValidator().validate(raw)


@pytest.mark.parametrize('mode', ['ANSWER_DIRECTLY','ASK_CLARIFICATION','OUT_OF_SCOPE'])
def test_non_document_routes_never_carry_a_retrieval_query(mode):
    assert not parse_plan(PlanValidator().validate(plan(mode))).queries


def test_plan_rewrite_cannot_invent_numbers_from_old_assistant_prose():
    with pytest.raises(ExecutionError):
        PlanValidator().validate(plan('SEARCH_ASSOCIATION_DOCUMENTS','Hội phí 350.000 đồng?'))


async def test_genuine_clarification_uses_one_plan_and_one_reply_without_retrieval(monkeypatch):
    async def forbidden(*args): raise AssertionError('Account API is not needed for this route')
    monkeypatch.setattr('app.services.assistant_account_client.read_account',forbidden)
    service,grounded=Conversations(),Grounded([plan('ASK_CLARIFICATION'),'Bạn đang nói đến nội dung nào?'])
    result=await service._semantic_run(request(),'company','Cái đó thì sao?',grounded,None,
        PROMPTS['assistant.grounded.v7'],'fingerprint',0,[],None,None)
    assert result.total_tokens==28 and len(grounded.execution.calls)==2
    assert not grounded.retriever.calls and len(service.saved)==1


async def test_resolved_document_task_searches_once_and_keeps_original_conditions():
    service = Conversations()
    grounded = Grounded([plan('SEARCH_ASSOCIATION_DOCUMENTS','Thủ tục gia hạn gói Kết nối?'),
        'Hồ sơ được phản hồi trong hai ngày làm việc.'])
    result = await service._semantic_run(request(), 'company', 'Cái sau', grounded, None,
        PROMPTS['assistant.grounded.v7'], 'fingerprint', 0,
        pair('Phí gói Kết nối?', 'Bạn muốn đăng ký mới hay gia hạn?'), None, None)
    assert [c.capability for c in grounded.execution.calls] == ['assistant.understanding','assistant.grounded']
    assert 'gói Kết nối' in grounded.execution.calls[0].messages[-1].content
    assert grounded.retriever.calls[0].query == 'Thủ tục gia hạn gói Kết nối?'
    assert 'Cái sau' in '\n'.join(m.content for m in grounded.execution.calls[-1].messages)
    assert grounded.retriever.calls[0].association_document_ids == ('document',)
    assert result.total_tokens == 28 and result.history_message_count_used == 2


async def test_invalid_rewrite_does_not_fall_back_to_arbitrary_documents():
    service, grounded = Conversations(), Grounded([plan('SEARCH_ASSOCIATION_DOCUMENTS','Hội phí 350.000 đồng?')])
    with pytest.raises(ExecutionError):
        await service._semantic_run(request(), 'company', 'Cảm ơn', grounded, None,
            PROMPTS['assistant.grounded.v7'], 'fingerprint', 0, [], None, None)
    assert not grounded.retriever.calls and not service.saved


def test_clarification_never_replays_old_drafts_or_unsourced_assistant_facts():
    rows=pair('Soạn lời giới thiệu','OLD_DRAFT Nội dung ngoài phạm vi')+pair('Hội phí?','Phí 900.000 đồng')
    text='\n'.join(m.content for m in reply_messages(rows,'Quy trình?','ASK_CLARIFICATION',Settings(_env_file=None)))
    assert 'OLD_DRAFT' not in text and '900.000' not in text and 'Quy trình?' in text


async def test_account_tool_is_called_only_for_account_route_and_is_never_document_evidence(monkeypatch):
    from app.schemas.assistant_account import AssistantAccountContext
    from app.db.base import utc_now
    command = request(); called = []
    context = AssistantAccountContext(tenant_id=command.tenant_id, external_actor_id=command.external_actor_id,
        company_id=uuid4(), observed_at=utc_now(), membership_status='ACTIVE', membership_fee_status='PAID')
    async def read(req, settings): called.append(req); return context
    monkeypatch.setattr('app.services.assistant_account_client.read_account', read)
    service = Conversations()
    grounded = Grounded([plan('READ_MY_ACCOUNT','FEE')])
    result = await service._semantic_run(command, 'company-membership-service', 'Tôi đóng hội phí chưa?', grounded,
        None, PROMPTS['assistant.grounded.v7'], 'fingerprint', 0, [], None, None)
    assert len(called) == 1 and not grounded.retriever.calls and not result.citations
    assert result.retrieved_chunk_count == 0 and len(service.saved) == 1


def test_account_state_does_not_need_an_unchecked_model_assertion():
    from app.services.assistant_account import account_response
    text, missing = account_response(None,'FEE')
    assert missing and 'đã thanh toán' not in text


def test_planner_subject_cannot_be_borrowed_from_demonstrations_or_hidden_metadata():
    raw=json.dumps({'mode':'SEARCH_ASSOCIATION_DOCUMENTS','query':'Phí gói Minh họa bao nhiêu?','subject':'gói Minh họa'},ensure_ascii=False)
    with pytest.raises(ExecutionError):
        PlanValidator(source_text=json.dumps({'state':{},'current_message':'Bao nhiêu vậy?'})).validate(raw)


@pytest.mark.parametrize('text',['Vâng, có gì cần giúp nữa không ạ.','Bạn có cần thêm trợ giúp không.'])
def test_closing_reply_does_not_ask_again_with_a_period_instead_of_question_mark(text):
    with pytest.raises(ExecutionError):
        JsonTextValidator(AssistantOutputValidator(1000),questions=False).validate(json.dumps({'text':text}))


@pytest.mark.parametrize('text', ['Đăng ký từ ngày 21/10 đến ngày 28/10/2026.',
    'Hạn đăng ký là ngày 28/10.'])
def test_short_calendar_dates_are_completed_only_from_unique_source_year(text):
    value=EvidenceBoundOutputValidator(AssistantOutputValidator(2000),1,EVIDENCE,complete_dates=True).validate(text)
    assert '28/10/2026' in value


@pytest.mark.parametrize('text,evidence', [('Hạn đăng ký là ngày 21/10.',EVIDENCE),
    ('Hạn đăng ký là ngày 28/10.',EVIDENCE+' Hạn khác là ngày 28/10/2027.')])
def test_wrong_roles_or_ambiguous_years_are_not_repaired_by_copying_a_source_sentence(text,evidence):
    with pytest.raises(ExecutionError):
        EvidenceBoundOutputValidator(AssistantOutputValidator(2000),1,evidence,complete_dates=True).validate(text)


async def test_missing_documents_can_recover_with_the_authorized_account_tool(monkeypatch):
    from app.schemas.assistant_account import AssistantAccountGrant, AssistantAccountContext
    from app.db.base import utc_now
    company=uuid4();cmd=request(no_evidence_message='Chưa có tài liệu phù hợp.').model_copy(update={
        'owner_tool':AssistantAccountGrant(company_id=company,ticket='secret-owner-read')})
    context=AssistantAccountContext(tenant_id=cmd.tenant_id,external_actor_id=cmd.external_actor_id,
        company_id=company,observed_at=utc_now(),membership_status='ACTIVE',package_name='Gói được xác minh')
    reads=[]
    async def read(*args):reads.append(1);return context
    monkeypatch.setattr('app.services.assistant_account_client.read_account',read)
    first=json.dumps({'mode':'SEARCH_ASSOCIATION_DOCUMENTS','query':'Gói tôi đang dùng là gì?','subject':'Gói'},ensure_ascii=False)
    grounded=Grounded([first,'{"field":"PACKAGE"}'])
    async def empty(query):grounded.retriever.calls.append(query);return ()
    grounded.retriever.retrieve=empty;service=Conversations()
    result=await service._semantic_run(cmd,'company-membership-service','Gói tôi đang dùng là gì?',grounded,None,
        PROMPTS['assistant.grounded.v7'],'fingerprint',0,[],None,None)
    assert 'Gói được xác minh' in result.content and not result.citations and len(reads)==1
    assert result.total_tokens==28 and len(grounded.execution.calls)==2
    assert grounded.execution.calls[0].idempotency_key != grounded.execution.calls[1].idempotency_key
    assert 'secret-owner-read' not in '\n'.join(m.content for c in grounded.execution.calls for m in c.messages)


async def test_focus_query_does_not_reintroduce_a_negated_old_topic_and_is_bounded():
    service=Conversations();grounded=Grounded([plan('SEARCH_ASSOCIATION_DOCUMENTS','Quy định gia hạn gói Kết nối?'),
        'Hồ sơ được phản hồi trong hai ngày làm việc.'])
    message='Không hỏi về sự kiện cũ nữa. '+('Giải thích rõ hơn. '*140)+'Tôi hỏi gói Kết nối vào ngày 20/03/2037.'
    result=await service._semantic_run(request(),'company',message,grounded,None,PROMPTS['assistant.grounded.v7'],
        'fingerprint',0,[],None,None)
    query=grounded.retriever.calls[0].query
    assert len(query)<=2048 and 'sự kiện' not in query and '20/03/2037' in query
    assert message in '\n'.join(m.content for m in grounded.execution.calls[-1].messages)


async def test_output_repair_budget_is_shared_across_planning_and_generation():
    class RepairedPlan(Execution):
        async def execute(self,*args,**kwargs):
            result=await super().execute(*args,**kwargs)
            if len(self.calls)==1:
                from dataclasses import replace
                return replace(result,output_repaired=True)
            return result
    grounded=Grounded([]);grounded.execution=RepairedPlan([plan('ASK_CLARIFICATION'),'Bạn muốn tìm hiểu nội dung nào?'])
    service=Conversations()
    await service._semantic_run(request(),'company','Cái đó thì sao?',grounded,None,
        PROMPTS['assistant.grounded.v7'],'fingerprint',0,[],None,None)
    assert grounded.execution.options[0]['repair_invalid_output']
    assert not grounded.execution.options[1]['repair_invalid_output']

