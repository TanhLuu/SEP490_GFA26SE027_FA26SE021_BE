import json
from dataclasses import replace
from types import SimpleNamespace
from unittest.mock import AsyncMock
from uuid import uuid4

import pytest

from app.core.errors import ErrorCode,ExecutionError
from app.core.config import Settings
from app.features.assistant.document_evidence import EvidenceQuote,DocumentAnswerValidator
from app.features.assistant.multi_document_evidence import review_documents,finish_multi_answer
from app.features.assistant.document_reading import balanced_reading_batches
from app.features.assistant.document_workflow import READ_PROMPT
from app.features.knowledge.retrieval_ranking import fuse_query_hits
from app.features.knowledge.schemas import ContextHit
from app.features.execution.schemas import ExecutionRequest,Message,ExecutionResult


def quote(text,index=0,document=None,title=None):
    document=document or uuid4()
    hit=ContextHit(uuid4(),document,uuid4(),'ASSOCIATION_DOCUMENT','tenant',str(document),'1',
        title or f'Policy {index}',index,text,'test-hash',.02)
    return EvidenceQuote(hit,text)


def command():
    return ExecutionRequest(tenant_id=uuid4(),correlation_id='multi-test',capability='assistant.grounded',
        messages=(Message(role='user',content='Compare policies.'),))


def result(quote_text,verdict='SUPPORTED'):
    return ExecutionResult(uuid4(),'SUCCEEDED',None,None,content=json.dumps({
        'passages':[{'source':1,'quote':quote_text}] if verdict!='NO_EVIDENCE' else []}))


async def test_every_document_retains_its_proof_beyond_the_old_two_passage_limit():
    quotes=tuple(quote(f'The membership requirement for category {i} is certified registration.',i) for i in range(5))
    execution=SimpleNamespace(execute=AsyncMock(side_effect=[result(q.quote,'EXTRACT') for q in quotes]))
    reviewed=await review_documents(execution,command(),'Summarize the five policies.',quotes,32000,8)
    assert len(reviewed.quotes)==5 and reviewed.calls==5 and not reviewed.partial
    assert {q.hit.document_id for q in reviewed.quotes}=={q.hit.document_id for q in quotes}
    for call,original in zip(execution.execute.await_args_list,quotes):
        sources=json.loads(call.args[0].messages[-1].content)['sources']
        assert sources==[{'source':1,'quote':original.quote}]


async def test_review_budget_is_shared_fairly_between_documents_before_more_chunks():
    large=uuid4()
    quotes=tuple(quote('A required membership policy paragraph with supporting information.',i,large) for i in range(6))
    other=quote('A different document contains its own necessary membership requirement.')
    execution=SimpleNamespace(execute=AsyncMock(side_effect=[result(quotes[0].quote),result(other.quote)]))
    reviewed=await review_documents(execution,command(),'Explain both policies.',(*quotes,other),32000,2)
    assert reviewed.partial and reviewed.calls==2
    assert {q.hit.document_id for q in reviewed.quotes}=={large,other.hit.document_id}


async def test_an_irrelevant_document_does_not_discard_complementary_sources():
    a=quote('Membership applicants must provide certified company registration.')
    b=quote('Event attendance requires an active membership registration.')
    execution=SimpleNamespace(execute=AsyncMock(side_effect=[result('', 'NO_EVIDENCE'),result(b.quote,'EXTRACT')]))
    reviewed=await review_documents(execution,command(),'What is required?',(a,b),32000,8)
    assert reviewed.quotes==(b,) and not reviewed.partial


async def test_an_invalid_document_review_is_reported_partial_without_inventing_evidence():
    a=quote('Membership applicants must provide certified company registration.')
    b=quote('Event attendance requires an active membership registration.')
    execution=SimpleNamespace(execute=AsyncMock(side_effect=[ExecutionError(ErrorCode.ASSISTANT_INVALID_RESPONSE),result(b.quote)]))
    reviewed=await review_documents(execution,command(),'What is required?',(a,b),32000,8)
    assert reviewed.partial and reviewed.quotes==(b,)


@pytest.mark.parametrize('code',[ErrorCode.TIMEOUT,ErrorCode.ENTITLEMENT_DENIED,ErrorCode.ANALYSIS_LIMIT_REACHED])
async def test_multi_review_never_swallows_timeout_or_admission_errors(code):
    execution=SimpleNamespace(execute=AsyncMock(side_effect=ExecutionError(code)))
    with pytest.raises(ExecutionError) as failed:
        await review_documents(execution,command(),'What is required?',(quote('A complete original membership requirement passage.'),),32000,8)
    assert failed.value.code==code


def test_a_draft_omitting_documents_falls_back_to_all_five_named_sources():
    quotes=tuple(quote(f'The membership category {i} requires certified company registration.',i) for i in range(5))
    validator=DocumentAnswerValidator(quotes,4000,'Summarize the five policies.','en',5)
    draft=json.dumps({'sections':[{'text':quotes[0].quote,'sources':[1]}]})
    content,extracted,partial=finish_multi_answer(draft,quotes,validator)
    rows=json.loads(content)['sections']
    assert extracted and not partial and len(rows)==5
    assert {i for row in rows for i in row['sources']}==set(range(1,6))
    assert all(q.hit.title in content for q in quotes)


def test_conflicting_fees_stay_with_their_sources_without_choosing_the_latest_upload():
    quotes=(quote('The annual membership fee is 2000000 VND.',title='Policy 2026'),
        quote('The annual membership fee is 3000000 VND.',title='Policy amendment'))
    quotes=(quotes[0],EvidenceQuote(replace(quotes[1].hit,source_version='99'),quotes[1].quote))
    validator=DocumentAnswerValidator(quotes,4000,'Compare the annual fees.','en',4)
    draft=json.dumps({'sections':[{'text':'The annual membership fee is 3000000 VND.','sources':[2]}]})
    content,extracted,partial=finish_multi_answer(draft,quotes,validator)
    rows=json.loads(content)['sections']
    assert extracted and not partial and len(rows)==2
    assert rows[0]['sources']==[1] and '2000000' in rows[0]['text']
    assert rows[1]['sources']==[2] and '3000000' in rows[1]['text']
    assert '99' not in content


def test_a_complete_source_bound_draft_can_remain_fluent():
    quotes=(quote('Applicants must submit a signed membership form.'),quote('Applicants must submit certified registration papers.'))
    validator=DocumentAnswerValidator(quotes,4000,'What documents must applicants submit?','en',4)
    draft=json.dumps({'sections':[{'text':q.quote,'sources':[index]} for index,q in enumerate(quotes,1)]})
    assert finish_multi_answer(draft,quotes,validator)==(draft,False,False)


def test_identical_facts_keep_both_document_provenances():
    a=quote('Applicants must submit a signed membership form.')
    b=quote(a.quote)
    duplicate=EvidenceQuote(replace(a.hit,chunk_id=uuid4()),a.quote)
    hits=fuse_query_hits(((a.hit,b.hit,duplicate.hit),),10)
    assert len(hits)==2 and {hit.document_id for hit in hits}=={a.hit.document_id,b.hit.document_id}


def test_a_long_first_document_cannot_exhaust_the_read_budget_before_other_documents():
    a=quote(('Original policy paragraph with important membership conditions.\n'*80),document=uuid4())
    b=quote('Another document states a required supporting membership certificate.')
    settings=Settings(_env_file=None,AI_ENVIRONMENT='Test')
    batches=balanced_reading_batches((a.hit,b.hit),'What conditions apply?','en',READ_PROMPT.instruction,settings,4096)
    assert batches[0][0].hit.document_id==a.hit.document_id
    assert batches[1][0].hit.document_id==b.hit.document_id
    assert len(batches)>2


def test_output_budget_omissions_are_visible_as_partial():
    quotes=tuple(quote('A complete membership policy has a supporting requirement. '*3,i) for i in range(5))
    validator=DocumentAnswerValidator(quotes,400,'Summarize.','en',5)
    content,extracted,partial=finish_multi_answer(None,quotes,validator)
    assert extracted and partial and len(content)>0
    assert len(json.loads(content)['sections'])<5


@pytest.mark.parametrize('message',[
    'Summarize all selected documents.', 'Tóm tắt tất cả tài liệu đã chọn.',
])
def test_an_explicit_all_document_request_does_not_silently_shrink_to_the_catalog(message):
    from app.features.assistant.assistant_documents import all_documents_requested
    assert all_documents_requested(message)


@pytest.mark.parametrize('message',[
    'Do not summarize all documents; only use Policy A.',
    'Tóm tắt tất cả tài liệu ngoại trừ bản hướng dẫn cũ.',
    'Explain the rules for all members.',
])
def test_negation_exclusions_and_all_members_never_widen_document_scope(message):
    from app.features.assistant.assistant_documents import all_documents_requested
    assert not all_documents_requested(message)


@pytest.mark.parametrize('value',['4-8402-69665265219','999999999999999999999-12-01','2026-13-01','32/12/2026'])
def test_identifier_fragments_and_invalid_dates_cannot_crash_the_planner(value):
    from app.features.knowledge.temporal_evidence import canonical_date
    from app.features.execution.output_validation import evidence_numbers
    assert canonical_date(value) is None
    assert isinstance(evidence_numbers(value),set)


@pytest.mark.parametrize('value',['2026-11-30','30/11/2026'])
def test_real_calendar_dates_still_keep_their_canonical_form(value):
    from app.features.knowledge.temporal_evidence import canonical_date
    assert canonical_date(value)=='2026-11-30'


def test_complete_short_documents_need_no_lossy_selection_for_a_comparison():
    from app.features.assistant.document_workflow import direct_evidence
    from app.features.assistant.document_synthesis import synthesis_contract
    settings=Settings(_env_file=None,AI_ENVIRONMENT='Test')
    prompt,_,_=synthesis_contract(settings,2)
    quotes=(quote('The annual fee in 2025 is 4000000 VND.'),quote('The annual fee in 2026 is 2000000 VND.'))
    hits=tuple(q.hit for q in quotes)
    assert not direct_evidence(hits,'Compare fees.',(),command(),settings,32000,False,'COMPARE',prompt=prompt)
    complete=direct_evidence(hits,'Compare fees.',(),command(),settings,32000,False,'COMPARE',prompt=prompt,complete_scope=True)
    assert len(complete)==2 and {q.quote for q in complete}=={q.quote for q in quotes}


def test_long_document_comparisons_still_use_bounded_reading():
    from app.features.assistant.document_workflow import direct_evidence
    from app.features.assistant.document_synthesis import synthesis_contract
    settings=Settings(_env_file=None,AI_ENVIRONMENT='Test')
    prompt,_,_=synthesis_contract(settings,2)
    hits=(quote('The annual fee policy applies to membership. '*30).hit,quote('The annual fee is 2000000 VND.').hit)
    assert not direct_evidence(hits,'Compare fees.',(),command(),settings,32000,False,'COMPARE',prompt=prompt,complete_scope=True)
