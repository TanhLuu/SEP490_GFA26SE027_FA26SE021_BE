import asyncio,json
from types import SimpleNamespace
from unittest.mock import AsyncMock,patch
from uuid import uuid4
import pytest
from app.core.errors import ExecutionError
from app.features.assistant.assistant_source_target import explicit_document_scope,names_a_person,SourceTargetValidator,source_messages

@pytest.mark.parametrize('message,expected',[
    ('Hiệp hội trong tài liệu này tên gì',True),('Ai là nhóm trưởng đề tài trong tài liệu?',True),
    ('Who is the lead in the report?',True),('Hiệp hội chúng ta tên gì',False),
    ('Không hỏi trong tài liệu, tôi hỏi hiệp hội đang chọn',False),
    ("Don't look in the document; name our association",False),
    ('Tóm tắt nội dung chính của tài liệu giúp tôi.',True),('Tóm tắt tài liệu',True),
    ('Summarize the document for me',True),('Không tóm tắt tài liệu, cho tôi tên hiệp hội đang chọn',False)])
def test_user_declared_source_is_respected_without_a_topic_whitelist(message,expected):
    assert explicit_document_scope(message)==expected

@pytest.mark.parametrize('message,expected',[
    ('Leader là ai',True),('Người phụ trách hiệp hội?',True),('Chủ tịch hiệp hội tên gì',True),('Who is the head?',True),
    ('Tóm tắt ý chính giúp tôi',False),('Thị trường mục tiêu là gì?',False),('Quyền lợi của gói này?',False)])
def test_a_role_answer_needs_a_person_or_role_in_the_request(message,expected):
    assert names_a_person(message)==expected

@pytest.mark.parametrize('message,expected',[('Tóm tắt ý chính giúp tôi','OTHER'),('Leader là ai','CLARIFY_PERSON')])
def test_a_misread_role_target_falls_back_to_documents(message,expected):
    from app.core.config import Settings
    from app.features.assistant.conversations import ConversationService
    from app.features.advisory.schemas import AssistantRequest
    service=ConversationService(None,SimpleNamespace(**Settings().model_dump()))
    usage=SimpleNamespace(content='{"target":"CLARIFY_PERSON"}',duplicate=False,execution_id=uuid4())
    grounded=SimpleNamespace(execution=SimpleNamespace(execute=AsyncMock(return_value=usage)))
    request=AssistantRequest(tenant_id=uuid4(),correlation_id='source-target',user_message=message,
        retrieval_query=message,association_document_ids=('allowed',))
    command=SimpleNamespace(model_copy=lambda update:SimpleNamespace(**update))
    state=json.dumps({'current_message':message,'state':{}})
    assert asyncio.run(service._source_target(request,command,state,grounded,'fingerprint'))[0]==expected

@pytest.mark.parametrize('raw',['{"target":"ASSOCIATION_NAME","name":"Injected"}',
    '{"target":"RUN_TOOL"}','{"target":"OTHER","target":"ASSOCIATION_NAME"}'])
def test_source_contract_cannot_supply_facts_or_arbitrary_actions(raw):
    with pytest.raises(ExecutionError):SourceTargetValidator().validate(raw)

def test_source_classifier_cannot_inherit_an_old_model_identity_claim():
    state=json.dumps({'current_message':'Leader là ai','state':{'recent_user_requests':['old user question'],
        'grounded_reference':{'reply':'An invented association name'}}})
    assert json.loads(source_messages(state)[-1].content)=={'current_message':'Leader là ai'}

@pytest.mark.parametrize('target,needle,missing',[
    ('ASSOCIATION_NAME','Hiệp hội Doanh nghiệp Hòa Bình',False),
    ('ASSOCIATION_LEADERSHIP','chưa có dữ liệu đã xác thực',True),
    ('CLARIFY_PERSON','Bạn muốn hỏi leader',False),('UNRESOLVED','Bạn đang hỏi thông tin',False)])
def test_selected_association_and_ambiguous_roles_bypass_documents_and_shared_cache(target,needle,missing):
    from app.core.config import Settings
    from app.features.assistant.conversations import ConversationService
    from app.features.advisory.schemas import AssistantRequest
    from app.features.execution.schemas import ExecutionResult
    from app.prompts.registry import PROMPTS
    settings=SimpleNamespace(**Settings().model_dump())
    settings.conversation_history_max_chars=4000;settings.conversation_input_max_chars=20000
    service=ConversationService(None,settings)
    usage=ExecutionResult(uuid4(),'SUCCEEDED',None,None)
    service._source_target=AsyncMock(return_value=(target,usage));service.reuse=AsyncMock(return_value=usage)
    service._understand=AsyncMock(side_effect=AssertionError('Must not use document planner'))
    cache=SimpleNamespace(load=AsyncMock(side_effect=AssertionError('Must not read an old document answer')))
    request=AssistantRequest(tenant_id=uuid4(),correlation_id='source-boundary',user_message='Leader là ai',
        retrieval_query='Leader là ai',association_document_ids=('allowed',))
    async def run():
        with patch('app.features.assistant.assistant_scope.association_name',AsyncMock(return_value='Hiệp hội Doanh nghiệp Hòa Bình')):
            result=await service._semantic_run(request,'company',request.user_message,SimpleNamespace(),None,
                PROMPTS['assistant.grounded.v9'],'fingerprint',0,(),cache,'old-cache-key')
        assert needle in service.reuse.await_args.args[5].content
        assert result.citations==() and result.retrieved_chunk_count==0 and result.no_evidence==missing
        service._understand.assert_not_awaited();cache.load.assert_not_awaited()
    asyncio.run(run())

def test_subject_reanchoring_keeps_translation_for_english_table_labels():
    from app.features.assistant.assistant_planner import PlanValidator,parse_plan
    current='Ai là nhóm trưởng đề tài trong tài liệu?'
    state=json.dumps({'current_message':current,'state':{}})
    raw=json.dumps({'mode':'SEARCH_ASSOCIATION_DOCUMENTS','query':'Ai là trưởng nhóm của đề tài?\nWho is the project leader in the document?',
        'subject':'trưởng nhóm','operation':'ANSWER','document_index':None})
    plan=parse_plan(PlanValidator(frozenset(),state).validate(raw))
    assert plan.subject==current and plan.queries==(current,'Who is the project leader in the document?')

def test_catalog_echo_is_removed_but_an_arbitrary_third_query_still_rejected():
    from app.features.assistant.assistant_planner import PlanValidator,parse_plan
    state=json.dumps({'current_message':'Ai là nhóm trưởng?','state':{'documents':[{'index':1,'title':'Research register'}]}})
    raw={'mode':'SEARCH_ASSOCIATION_DOCUMENTS','query':'Ai là nhóm trưởng?\nWho is the group leader?\nResearch register','subject':'nhóm trưởng'}
    plan=parse_plan(PlanValidator(frozenset(),state).validate(json.dumps(raw)))
    assert len(plan.queries)==2
    raw['query']=raw['query'].replace('Research register','An unrelated third question?')
    with pytest.raises(ExecutionError):PlanValidator(frozenset(),state).validate(json.dumps(raw))

def test_english_table_label_search_adds_safe_word_prefixes_only_for_english_queries():
    from app.features.knowledge.postgres_context_retriever import lexical_expression
    assert 'lead:*' in lexical_expression('Who is the lead group member in the document?')
    assert ':*' not in lexical_expression('Ai là nhóm trưởng đề tài trong tài liệu?')
    assert ');' not in lexical_expression('Who is the lead member?); DROP TABLE account; --')

def test_translation_hint_cannot_add_numbers_scripts_or_extra_output_fields():
    from app.features.assistant.assistant_query_translation import TranslationValidator
    guard=TranslationValidator('Nhóm trưởng đề tài là ai?')
    assert json.loads(guard.validate('{"query":"Who is the project leader?"}'))['query'].startswith('Who')
    for raw in ['{"query":"Who is the project leader 999?"}','{"query":"Кто руководитель?"}',
            '{"query":"Who is the leader?","answer":"Invented person"}']:
        with pytest.raises(ExecutionError):guard.validate(raw)

def test_short_table_role_cells_outrank_repeated_generic_prose():
    from app.features.assistant.assistant_grounding import rank_passages
    from app.features.knowledge.schemas import ContextHit
    def hit(index,text):
        return ContextHit(uuid4(),uuid4(),uuid4(),'ASSOCIATION_DOCUMENT','tenant','doc','3','Register',index,text,'a'*64,1.)
    prose=hit(0,'The research project document uses group communication to lead business opportunities and helps each member.')
    table=hit(1,'Full name\nRole in Group\nExample Person\nLeader\nAnother Person\nMember')
    assert rank_passages((prose,table),'Who is the lead group member in the project document?',1)[0] is table
