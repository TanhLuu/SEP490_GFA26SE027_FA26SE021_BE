"""Latency shortcuts retain original evidence, access checks and cancellation."""
import asyncio
import json
from dataclasses import replace
from contextlib import asynccontextmanager
from types import SimpleNamespace
from unittest.mock import AsyncMock, patch
from uuid import uuid4

import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.assistant.assistant_progress import progress_sink
from app.features.assistant.document_evidence import QuoteSelectionValidator, quote_selection_schema
from app.features.assistant.document_reading import ReadPassage
from app.features.assistant.document_workflow import read_documents, READ_PROMPT
from app.features.execution.schemas import ExecutionResult
from app.features.knowledge.schemas import ContextHit, GroundedExecutionRequest


def source():
    return ContextHit(uuid4(), uuid4(), uuid4(), 'ASSOCIATION_DOCUMENT', 'tenant', 'guide',
        '1', 'Guide', 0, 'The annual membership fee is 120 dollars.', 'a'*64, 1.)


async def workflow(*, summary=False, operation='ANSWER', window=8192, revoked=False,
                   reader_failure=None, timeout=False, cancel=False, available=1, large=False, style='STANDARD'):
    hit=source()
    if large:hit=replace(hit,content=hit.content+' Supporting context.'*150)
    command=GroundedExecutionRequest(tenant_id=uuid4(), correlation_id='latency', capability='assistant.grounded',
        messages=[dict(role='user',content='What is the annual fee?')], retrieval_query='annual fee',
        source_types=('ASSOCIATION_DOCUMENT',), association_document_ids=('guide',), requested_max_output_tokens=768)
    settings=Settings().model_copy(update={'conversation_message_max_chars':4000,
        'document_read_timeout_seconds':0.01 if timeout else 30,
        'assistant_context_max_chars':2000 if large else 12000, 'assistant_answer_style':style})
    events=[];calls=[];cancelled=[]
    @asynccontextmanager
    async def sessions():yield object()
    async def execute(request,**kwargs):
        calls.append(kwargs['prompt'])
        data=json.loads(request.messages[-1].content)
        if kwargs['prompt']==READ_PROMPT:
            assert kwargs['response_schema']==quote_selection_schema(len(data['sources']))
            assert not kwargs['repair_invalid_output']
            if cancel:raise asyncio.CancelledError()
            if timeout:
                try:await asyncio.Event().wait()
                finally:cancelled.append(True)
            if reader_failure:raise ExecutionError(reader_failure)
            raw=dict(passages=[dict(source=1,quote=source().content)])
        else:
            assert 'Answer style: '+style in request.messages[0].content
            assert kwargs['prompt'].instruction in request.messages[0].content
            maximum={'CONCISE':2,'STANDARD':4,'DETAILED':6}[style]
            assert kwargs['response_schema']['properties']['sections']['maxItems']==maximum
            assert kwargs['validator'].max_sections==maximum
            assert data['sources'][0]['quote']==source().content
            raw=dict(sections=[dict(text='The annual membership fee is 120 dollars.',sources=[1])])
        return ExecutionResult(uuid4(),'SUCCEEDED',None,None,content=kwargs['validator'].validate(json.dumps(raw)))
    execution=SimpleNamespace(database=SimpleNamespace(sessions=sessions),execute=execute)
    grounded=SimpleNamespace(settings=settings,execution=execution)
    async def progress(value):events.append(value)
    with patch('app.features.assistant.document_workflow.collect_hits',AsyncMock(return_value=((hit,),available))), \
         patch('app.features.assistant.document_workflow.context_window',AsyncMock(return_value=window)), \
         patch('app.features.assistant.document_workflow.verify_hits',AsyncMock(return_value=not revoked)), \
         progress_sink(progress):
        try:
            result,_=await read_documents(grounded,command,['What is the annual fee?'],'What is the annual fee?',
                summary,operation=operation)
        except BaseException:
            if timeout:assert cancelled==[True] and calls==[READ_PROMPT]
            if revoked:assert not calls
            raise
    return result,calls,events


def test_small_lookup_uses_only_final_model_call_and_rechecks_sources():
    result,calls,events=asyncio.run(workflow())
    assert len(calls)==1 and READ_PROMPT not in calls
    assert result.coverage.read_calls==0 and result.coverage.chunks_read==1
    assert result.coverage.documents_read==1 and not result.coverage.partial
    assert result.citations[0].excerpt==source().content
    assert [e['stage'] for e in events]==['SEARCHING','SYNTHESIZING']
    with pytest.raises(ExecutionError) as error:asyncio.run(workflow(revoked=True))
    assert error.value.code==ErrorCode.CONTEXT_NOT_FOUND


@pytest.mark.parametrize('style',['CONCISE','STANDARD','DETAILED'])
@pytest.mark.parametrize('summary',[False,True])
def test_saved_style_reaches_final_prompt_schema_and_validator_on_both_paths(style,summary):
    result,calls,_=asyncio.run(workflow(style=style,summary=summary))
    assert calls[-1].version=='document-synthesis-v2-'+style.lower()
    assert result.citations and result.content=='The annual membership fee is 120 dollars.'


@pytest.mark.parametrize('summary,operation',[(True,'ANSWER'),(False,'COMPARE'),(False,'EXPLAIN'),
                                           (False,'SUMMARIZE_SECTION')])
def test_complex_requests_keep_bounded_reader(summary,operation):
    result,calls,events=asyncio.run(workflow(summary=summary,operation=operation))
    assert calls[0]==READ_PROMPT and result.coverage.read_calls==1
    assert [(e['completed'],e['total']) for e in events if e['stage']=='READING']==[(0,1),(1,1)]


def test_lookup_that_does_not_fit_uses_reader():
    result,calls,_=asyncio.run(workflow(large=True))
    assert calls[0]==READ_PROMPT and result.coverage.read_calls>0


def test_direct_lookup_marks_retrieval_truncation_as_partial():
    result,_,_=asyncio.run(workflow(available=2))
    assert result.coverage.partial and 'not a complete' in result.content


@pytest.mark.parametrize('failure',[ErrorCode.ASSISTANT_INVALID_RESPONSE,ErrorCode.OUTPUT_TRUNCATED])
def test_invalid_reader_falls_back_only_to_original_passage(failure):
    result,_,_=asyncio.run(workflow(summary=True,reader_failure=failure))
    assert result.coverage.partial and result.citations[0].excerpt==source().content


def test_slow_batch_is_cancelled_and_returns_stable_timeout_without_synthesis():
    with pytest.raises(ExecutionError) as error:
        asyncio.run(workflow(summary=True,timeout=True))
    assert error.value.code==ErrorCode.TIMEOUT


def test_user_cancellation_is_not_converted_to_timeout_or_fallback():
    with pytest.raises(asyncio.CancelledError):asyncio.run(workflow(summary=True,cancel=True))


def test_schema_and_validator_bound_source_and_quote_count():
    schema=quote_selection_schema(2)
    assert schema['required']==['passages'] and not schema['additionalProperties']
    assert schema['properties']['passages']['items']['properties']['source']['maximum']==2
    hit=source();validator=QuoteSelectionValidator((ReadPassage(hit,hit.content),))
    for rows in ([dict(source=2,quote=hit.content)], [dict(source=1,quote=hit.content)]*3,
                 [dict(source=1,quote='An invented fact that does not occur in the source.')]):
        with pytest.raises(ExecutionError):validator.validate(json.dumps(dict(passages=rows)))
