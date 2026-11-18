"""Bounded multi-document reading uses original, authorized evidence throughout."""
import asyncio
import json
from contextlib import asynccontextmanager
from dataclasses import replace
from io import BytesIO
from types import SimpleNamespace
from unittest.mock import AsyncMock, patch
from uuid import uuid4

import pytest
from docx import Document
from sqlalchemy.dialects import postgresql

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.documents.extractors import extract_docx
from app.features.assistant.assistant_planner import parse_plan, PlanValidator
from app.features.assistant.assistant_progress import progress_sink
from app.features.assistant.assistant_topic import citation_records, public_citation, stored_coverage
from app.features.assistant.document_evidence import (EvidenceQuote, DocumentAnswerValidator,
    QuoteSelectionValidator, answer_material)
from app.features.assistant.document_read_budget import fits
from app.features.assistant.document_reading import ReadPassage, reading_batches, read_messages, verify_hits
from app.features.assistant.document_workflow import read_documents, READ_PROMPT
from app.features.execution.schemas import ExecutionRequest, ExecutionResult, DocumentReadCoverage
from app.features.knowledge.schemas import ContextHit, GroundedExecutionRequest


def hit(document='first', content='The annual membership fee is 120 dollars.'):
    return ContextHit(uuid4(), uuid4(), uuid4(), 'ASSOCIATION_DOCUMENT', 'tenant', document,
        '1', document, 0, content, 'a'*64, 1.)


def command(ids=('first', 'second')):
    return GroundedExecutionRequest(tenant_id=uuid4(),correlation_id='multidoc',capability='assistant.grounded',
        messages=[dict(role='user',content='Compare the fees')],retrieval_query='fees',
        source_types=('ASSOCIATION_DOCUMENT',),association_document_ids=ids,requested_max_output_tokens=768)


def test_multiple_document_plan_and_social_round_trip():
    docs=[dict(index=1,title='First guide',document_id='first'),dict(index=2,title='Second guide',document_id='second')]
    state=json.dumps(dict(current_message='Compare First guide and Second guide',state=dict(documents=docs)))
    raw=json.dumps(dict(mode='SEARCH_ASSOCIATION_DOCUMENTS',query='Compare First guide and Second guide',
        subject='First guide',operation='COMPARE',document_indices=[1,2],document_scope='SEARCH'))
    plan=parse_plan(PlanValidator(frozenset(),state).validate(raw))
    assert plan.document_indices==(1,2)
    social='{"mode":"ANSWER_DIRECTLY","act":"ACK"}'
    assert parse_plan(PlanValidator().validate(social)).social_act=='ACK'
    for indices in ([True], [1,1], [3]):
        data=json.loads(raw);data['document_indices']=indices
        with pytest.raises(ExecutionError): PlanValidator(frozenset(),state).validate(json.dumps(data))


def test_read_batches_fit_model_and_preserve_exact_slices():
    settings=Settings(AI_ASSISTANT_CONTEXT_MAX_CHARS=4000)
    source=hit(content=('The fee and eligibility remain together.\n'*100))
    batches=reading_batches([source], 'Summarize', 'en', READ_PROMPT.instruction, settings, 3000)
    assert len(batches)>1
    assert ''.join(p.text for batch in batches for p in batch)==source.content
    assert all(p.hit is source for batch in batches for p in batch)
    assert all(fits(read_messages('Summarize',b,'en',READ_PROMPT.instruction),3000,settings.document_read_output_tokens) for b in batches)


def test_fabricated_quote_or_cross_source_email_is_rejected():
    first=hit(content='Duy: duy@example.com. His annual fee is 120 dollars.')
    second=hit('second', 'Anh: anh@example.com. His annual fee is 240 dollars.')
    validator=QuoteSelectionValidator((ReadPassage(first,first.content),))
    with pytest.raises(ExecutionError): validator.validate(json.dumps(dict(passages=[dict(source=1,quote=second.content)])))
    selected=validator.validate(json.dumps(dict(passages=[dict(source=1,quote=first.content)])))
    assert json.loads(selected)['passages'][0]['quote']==first.content
    quotes=(EvidenceQuote(first,first.content),EvidenceQuote(second,second.content))
    validate=DocumentAnswerValidator(quotes,2000,'Compare the fees','en')
    with pytest.raises(ExecutionError):validate.validate(json.dumps(dict(sections=[dict(text='Contact anh@example.com.',sources=[1])])))
    result=validate.validate(json.dumps(dict(sections=[dict(text='The first annual fee is 120 dollars.',sources=[1]),
        dict(text='The second annual fee is 240 dollars.',sources=[2])])))
    content,cites=answer_material(result,quotes)
    assert cites[0].supports==(content.split('\n\n')[0],)
    assert cites[1].supports==(content.split('\n\n')[1],)
    coverage=DocumentReadCoverage(2,2,2,2,1,False)
    records=citation_records(cites,content,coverage=coverage)
    assert public_citation(records[0]).excerpt==first.content
    assert stored_coverage(records)==coverage


@pytest.mark.parametrize('revoked,limited,cancelled',[(False,False,False),(True,False,False),(False,True,False),(False,False,True)])
def test_workflow_bounded_calls_progress_and_revocation(revoked,limited,cancelled):
    async def run():
        sources=[hit(),hit('second','The second annual membership fee is 240 dollars.')]
        if limited:sources.extend(hit(str(i),'Additional policy content with a fee of 120 dollars.') for i in range(4))
        settings=Settings(AI_DOCUMENT_READ_MAX_CALLS=1 if limited else 8).model_copy(
            update={'conversation_message_max_chars':4000})
        events=[]; calls=[]
        @asynccontextmanager
        async def sessions():yield object()
        async def execute(request,**kwargs):
            assert type(request) is ExecutionRequest and request.idempotency_key is None
            calls.append(request)
            if cancelled:raise asyncio.CancelledError()
            data=json.loads(request.messages[-1].content)
            if kwargs['prompt']==READ_PROMPT:
                raw=dict(passages=[dict(source=i,quote=row['content']) for i,row in enumerate(data['sources'],1)])
            else:
                raw=dict(sections=[dict(text='The annual membership fee is 120 dollars.',sources=[1])])
            content=kwargs['validator'].validate(json.dumps(raw))
            return ExecutionResult(uuid4(),'SUCCEEDED',None,None,content=content)
        execution=SimpleNamespace(database=SimpleNamespace(sessions=sessions),execute=execute)
        grounded=SimpleNamespace(settings=settings,execution=execution)
        verify=AsyncMock(side_effect=[True,False] if revoked else None,return_value=True)
        async def progress(value):events.append(value)
        with patch('app.features.assistant.document_workflow.collect_hits',AsyncMock(return_value=(tuple(sources),len(sources)))), \
             patch('app.features.assistant.document_workflow.context_window',AsyncMock(return_value=32768)), \
             patch('app.features.assistant.document_workflow.verify_hits',verify),progress_sink(progress):
            if revoked or cancelled:
                with pytest.raises(asyncio.CancelledError if cancelled else ExecutionError):
                    await read_documents(grounded,command(tuple(h.external_document_id for h in sources)),['Compare the fees'],'Compare the fees',True)
                assert len(calls)==1
            else:
                result,_=await read_documents(grounded,command(tuple(h.external_document_id for h in sources)),['Compare the fees'],'Compare the fees',True)
                assert result.coverage.partial==limited
                assert len(calls)==result.coverage.read_calls+1
                assert events[0]['stage']=='SEARCHING' and events[-1]['stage']=='SYNTHESIZING'
                assert result.citations[0].excerpt==sources[0].content
                if limited:assert 'not a complete' in result.content
    asyncio.run(run())


def test_source_recheck_preserves_tenant_allowlist_expiry_version_and_hash():
    statements=[];source=hit()
    class Session:
        async def execute(self,statement):
            statements.append(statement)
            return SimpleNamespace(mappings=lambda:SimpleNamespace(all=lambda:[source.__dict__]))
    async def run():
        grounded=SimpleNamespace(execution=SimpleNamespace(database=None),
            settings=Settings(AI_ASSOCIATION_DOCUMENT_SOURCE_TYPE='ASSOCIATION_DOCUMENT'))
        assert await verify_hits(Session(),grounded,command(),(source,))
        assert not await verify_hits(Session(),grounded,command(),(replace(source,source_version='2'),))
    asyncio.run(run())
    query=str(statements[0].compile(dialect=postgresql.dialect()))
    assert 'tenant_id =' in query and 'external_document_id IN' in query
    assert 'expires_at' in query and 'is_active IS true' in query
    assert 'source_version' in query and 'content_sha256' in query


def test_docx_rows_keep_person_email_relationships():
    document=Document();table=document.add_table(rows=1,cols=2)
    table.rows[0].cells[0].text='Name';table.rows[0].cells[1].text='Email'
    for name,email in [('Duy','duy@example.com'),('Anh','anh@example.com')]:
        cells=table.add_row().cells;cells[0].text=name;cells[1].text=email
    data=BytesIO();document.save(data)
    text,_=extract_docx(data.getvalue(),Settings())
    assert 'Name: Duy | Email: duy@example.com' in text
    assert 'Name: Anh | Email: anh@example.com' in text
